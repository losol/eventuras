#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.Invoicing.Projects;
using Eventuras.Services.Organizations.Settings;
using Microsoft.Extensions.Logging;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.Services.PowerOffice;

public class PowerOfficeService : IInvoicingProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly IOrganizationSettingsAccessorService _organizationSettingsAccessorService;
    private readonly PowerOfficeTokenCache _tokens;

    // When to read the sent state after a send request; PowerOffice settles it in a few seconds.
    internal static readonly TimeSpan[] SentStateChecks =
    [
        TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(1)
    ];

    internal Func<TimeSpan, Task> Delay { get; set; } = Task.Delay;

    public PowerOfficeService(
        ILogger<PowerOfficeService> logger,
        IOrganizationSettingsAccessorService organizationSettingsAccessorService,
        IHttpClientFactory httpClientFactory,
        PowerOfficeTokenCache tokens)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _organizationSettingsAccessorService = organizationSettingsAccessorService ??
                                               throw new ArgumentNullException(
                                                   nameof(organizationSettingsAccessorService));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
    }

    public bool AcceptPaymentProvider(PaymentProvider provider) =>
        provider is PaymentProvider.PowerOfficeEmailInvoice
            or PaymentProvider.PowerOfficeEHFInvoice;

    public async Task<InvoiceResult> CreateInvoiceAsync(InvoiceInfo info)
    {
        try
        {
            return await CreateSalesOrderAsync(info);
        }
        catch (PowerOfficeApiException ex)
        {
            _logger.LogWarning(ex, "PowerOffice rejected the invoice with {StatusCode}", ex.StatusCode);
            throw;
        }
    }

    private async Task<InvoiceResult> CreateSalesOrderAsync(InvoiceInfo info)
    {
        var client = await GetClientAsync();

        var result = new InvoiceResult();
        var store = new PowerOfficeCustomerStore(client);
        var sync = await CustomerSynchronizer.SyncAsync(store, CustomerDetails.FromInvoice(info), PolicyFor(info));
        result.CustomerSync = sync;
        if (store.EhfRejected)
        {
            result.Feedback.Add(new InvoiceFeedback(InvoiceFeedbackCodes.DeliveryFallback,
                InvoiceFeedbackSeverity.Warning,
                $"Organization number {info.CustomerVatNumber} is not registered for EHF, " +
                "so the invoice is sent as PDF by email."));
            _logger.LogWarning("PowerOffice customer {CustomerNo} is not registered for EHF; using email",
                sync.Customer.Id);
        }
        _logger.LogInformation(
            "PowerOffice customer {CustomerNo}: created {Created}, differing fields {Fields}",
            sync.Customer.Id, sync.Created, string.Join(", ", sync.Changes.Select(c => c.Field)));

        await CreateProductsIfNotExistsAsync(client, info);
        result.Project = await EnsureEventProjectAsync(client, info, result);

        var salesOrder = await client.CreateSalesOrderAsync(PowerOfficeInvoiceMapper.CreateSalesOrder(
            info, long.Parse(sync.Customer.Id, CultureInfo.InvariantCulture), result.Project?.Project.Code));
        result.InvoiceId = salesOrder.Id?.ToString()
                           ?? throw new InvoicingException("PowerOffice returned a sales order without an id.");
        _logger.LogInformation("PowerOffice sales order {SalesOrderNo} created as draft", salesOrder.SalesOrderNo);

        await AddChangeNoteAsync(client, salesOrder.Id!.Value, info, sync, result);

        if (await SendInvoicesEnabledAsync())
        {
            var delivery = store.EhfRejected ? InvoiceDelivery.Email : DeliveryFor(info);
            await SendAsync(client, salesOrder, delivery, sync.Customer.Details.Email, result);
        }

        return result;
    }

    // A failed send leaves the sales order as a draft in PowerOffice, so the invoice is kept either way.
    private async Task SendAsync(PowerOfficeClient client, PowerOfficeSalesOrder salesOrder,
        InvoiceDelivery delivery, string? email, InvoiceResult result)
    {
        var id = salesOrder.Id!.Value;
        var channel = delivery == InvoiceDelivery.Ehf ? "EHF" : "email";
        try
        {
            await client.CreateAndSendInvoiceAsync(id, delivery == InvoiceDelivery.Ehf
                ? new PowerOfficeSendInvoiceRequest { DeliveryType = PowerOfficeSendDeliveryType.EHF }
                : new PowerOfficeSendInvoiceRequest
                {
                    DeliveryType = PowerOfficeSendDeliveryType.PdfByEmail,
                    EmailAddress = email
                });
        }
        catch (Exception ex) when (ex is PowerOfficeApiException or HttpRequestException)
        {
            _logger.LogWarning(ex, "PowerOffice refused to send sales order {SalesOrderNo} by {Delivery}",
                salesOrder.SalesOrderNo, delivery);
            AddSendFailed(result, channel, (ex as PowerOfficeApiException)?.Reason ?? ex.Message);
            return;
        }

        var state = await WaitForSentStateAsync(client, id);
        if (!string.IsNullOrWhiteSpace(state?.LastErrorMessage))
        {
            _logger.LogWarning("PowerOffice could not send sales order {SalesOrderNo} by {Delivery}: {Error}",
                salesOrder.SalesOrderNo, delivery, state.LastErrorMessage);
            AddSendFailed(result, channel, state.LastErrorMessage);
            return;
        }

        result.SentBy = delivery;
        if (IsDelivered(state))
        {
            _logger.LogInformation("PowerOffice sent sales order {SalesOrderNo} as invoice {InvoiceNo} by {Delivery}",
                salesOrder.SalesOrderNo, state.InvoiceNo, delivery);
            result.Feedback.Add(new InvoiceFeedback(InvoiceFeedbackCodes.InvoiceSent, InvoiceFeedbackSeverity.Info,
                $"Invoice {state.InvoiceNo} is sent to the customer by {channel}."));
            return;
        }

        _logger.LogInformation("PowerOffice queued sales order {SalesOrderNo} for sending by {Delivery}",
            salesOrder.SalesOrderNo, delivery);
        result.Feedback.Add(new InvoiceFeedback(InvoiceFeedbackCodes.InvoiceSendQueued, InvoiceFeedbackSeverity.Info,
            $"Sales order {salesOrder.SalesOrderNo} is queued in PowerOffice to be sent by {channel}. " +
            "Refresh the payment status to see the outcome."));
    }

    private static void AddSendFailed(InvoiceResult result, string channel, string reason) =>
        result.Feedback.Add(new InvoiceFeedback(InvoiceFeedbackCodes.InvoiceSendFailed,
            InvoiceFeedbackSeverity.Warning,
            $"The invoice could not be sent by {channel}. " +
            $"{PowerOfficeSendErrors.Describe(PowerOfficeSendErrors.Classify(reason))} " +
            "It is kept as a draft in PowerOffice, where it can be corrected and sent.",
            reason));

    // While in transit the sent state can carry a temporary, negative invoice number.
    private static bool IsDelivered(PowerOfficeSentState? state) =>
        state is { SentDateTimeOffset: not null, IsInvoiceBeingProcessed: not true, InvoiceNo: > 0 };

    // Delivered or failed, or the last state read if neither shows up in time.
    private async Task<PowerOfficeSentState?> WaitForSentStateAsync(PowerOfficeClient client, Guid salesOrderId)
    {
        PowerOfficeSentState? state = null;
        foreach (var wait in SentStateChecks)
        {
            await Delay(wait);
            try
            {
                state = await client.GetSentStateAsync(salesOrderId);
            }
            catch (Exception ex) when (ex is PowerOfficeApiException or HttpRequestException)
            {
                _logger.LogWarning(ex, "Could not read the sent state of sales order {SalesOrderId}", salesOrderId);
                return null;
            }

            if (IsDelivered(state) || !string.IsNullOrWhiteSpace(state?.LastErrorMessage))
            {
                return state;
            }
        }

        return state;
    }

    public async Task<InvoiceDelivery?> GetDirectDeliveryAsync(InvoiceInfo info) =>
        await SendInvoicesEnabledAsync() ? DeliveryFor(info) : null;

    // EHF needs an organization number; anything else goes by email.
    private static InvoiceDelivery DeliveryFor(InvoiceInfo info) =>
        info.PaymentMethod == PaymentProvider.PowerOfficeEHFInvoice
        && CustomerDetails.NormalizeVatNumber(info.CustomerVatNumber) != null
            ? InvoiceDelivery.Ehf
            : InvoiceDelivery.Email;

    private async Task<bool> SendInvoicesEnabledAsync() => await IsOnAsync(PowerOfficeConstants.SendInvoicesKey);

    // A code someone set on the event is never replaced, and a failure leaves the invoice without a project.
    private async Task<ProjectSyncResult?> EnsureEventProjectAsync(PowerOfficeClient client, InvoiceInfo info,
        InvoiceResult result)
    {
        if (!string.IsNullOrWhiteSpace(info.ProjectCode) || info.Event == null || !await CreateProjectsEnabledAsync())
        {
            return null;
        }

        var wanted = await WantedProjectAsync(info.Event, null);
        try
        {
            var project = await ProjectSynchronizer.EnsureAsync(new PowerOfficeProjectStore(client), wanted);
            _logger.LogInformation("PowerOffice project {ProjectCode} for event {EventId}: created {Created}",
                project.Project.Code, info.Event.Id, project.Created);
            return project;
        }
        catch (Exception ex) when (ex is PowerOfficeApiException or HttpRequestException or InvoicingException)
        {
            _logger.LogWarning(ex, "Could not set up PowerOffice project {ProjectCode} for event {EventId}",
                wanted.Code, info.Event.Id);
            result.Feedback.Add(new InvoiceFeedback(InvoiceFeedbackCodes.ProjectCreateFailed,
                InvoiceFeedbackSeverity.Warning,
                $"Project {wanted.Code} could not be created in the accounting system, " +
                "so the invoice was sent without a project."));
            return null;
        }
    }

    // The event's own code when set, else the prefixed event id; named after the event either way.
    private async Task<AccountingProject> WantedProjectAsync(InvoiceEvent invoiceEvent, string? projectCode)
    {
        var prefix = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.ProjectCodePrefixKey);
        var wanted = ProjectSynchronizer.ForEvent(invoiceEvent, prefix);
        return string.IsNullOrWhiteSpace(projectCode) ? wanted : wanted with { Code = projectCode.Trim() };
    }

    private async Task<bool> CreateProjectsEnabledAsync() => await IsOnAsync(PowerOfficeConstants.CreateProjectsKey);

    private async Task<bool> IsOnAsync(string key)
    {
        var configured = await _organizationSettingsAccessorService.GetOrganizationSettingByNameAsync(key);
        return bool.TryParse(configured?.Trim(), out var enabled) && enabled;
    }

    // Customers have no notes in v2, so the change is recorded on the sales order.
    private async Task AddChangeNoteAsync(PowerOfficeClient client, Guid salesOrderId, InvoiceInfo info,
        CustomerSyncResult sync, InvoiceResult result)
    {
        var note = PowerOfficeCustomerMapper.DescribeChanges(sync.Changes, info.InvoicedBy);
        if (note == null)
        {
            return;
        }

        try
        {
            await client.AddSalesOrderNoteAsync(salesOrderId, note);
        }
        catch (Exception ex) when (ex is PowerOfficeApiException or HttpRequestException)
        {
            _logger.LogWarning(ex, "Could not add the customer change note to sales order {SalesOrderId}", salesOrderId);
            result.Feedback.Add(new InvoiceFeedback(InvoiceFeedbackCodes.ChangeNoteFailed,
                InvoiceFeedbackSeverity.Warning,
                "The customer was updated, but the note about the change could not be added to the sales order."));
        }
    }

    // The sales order id carries over to the invoice, whether a person sends the draft in Go or it is sent by API.
    public async Task<InvoicePaymentStatus> GetPaymentStatusAsync(Invoice invoice)
    {
        if (!Guid.TryParse(invoice.ExternalInvoiceId, out var salesOrderId))
        {
            return new InvoicePaymentStatus(InvoicePaymentState.Unknown,
                Message: "The invoice has no PowerOffice sales order id.");
        }

        var client = await GetClientAsync();
        try
        {
            var outgoing = await client.FindOutgoingInvoiceAsync(salesOrderId);
            var sentState = outgoing == null ? await client.GetSentStateAsync(salesOrderId) : null;
            var matched = outgoing != null && PowerOfficePaymentStatusMapper.NeedsMatch(outgoing)
                ? await ReadMatchAsync(client, salesOrderId, outgoing.MatchId!.Value)
                : null;
            var status = PowerOfficePaymentStatusMapper.Map(outgoing, sentState, matched?.Entries,
                matched is { Entries: null });
            _logger.LogInformation("PowerOffice sales order {SalesOrderId} payment status: {State}",
                salesOrderId, status.State);
            return status;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Could not reach PowerOffice for sales order {SalesOrderId}", salesOrderId);
            throw new InvoicingException($"Could not reach PowerOffice: {ex.Message}", ex);
        }
    }

    // Without customer ledger access a settled invoice is reported as settled, not as paid, credited or written off.
    private async Task<LedgerMatch> ReadMatchAsync(PowerOfficeClient client, Guid salesOrderId, long matchId)
    {
        if (!await IsOnAsync(PowerOfficeConstants.ReadCustomerLedgerKey))
        {
            return new LedgerMatch(null);
        }

        try
        {
            return new LedgerMatch(await client.GetLedgerEntriesByMatchIdAsync(matchId));
        }
        catch (PowerOfficeApiException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized
                                                     or HttpStatusCode.Forbidden)
        {
            _logger.LogInformation(
                "PowerOffice denied the customer ledger ({StatusCode}) for sales order {SalesOrderId}; reporting it as settled",
                (int)ex.StatusCode, salesOrderId);
            return new LedgerMatch(null);
        }
    }

    private sealed record LedgerMatch(List<PowerOfficeLedgerEntry>? Entries);

    public async Task<CustomerPreview> PreviewCustomerAsync(InvoiceInfo info) =>
        await CustomerSynchronizer.PreviewAsync(
            new PowerOfficeCustomerStore(await GetClientAsync()), CustomerDetails.FromInvoice(info), PolicyFor(info));

    private static CustomerSyncPolicy PolicyFor(InvoiceInfo info) =>
        info.CustomerFieldsToUpdate == null
            ? CustomerSyncPolicy.Default
            : CustomerSyncPolicy.Overwrite(info.CustomerFieldsToUpdate);

    private async Task<PowerOfficeClient> GetClientAsync()
    {
        // Per-organization keys from the organization settings.
        var appKey = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.ApplicationKey);
        var clientKey = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.ClientKey);
        var subscriptionKey = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.SubscriptionKey);

        if (string.IsNullOrWhiteSpace(appKey) || string.IsNullOrWhiteSpace(clientKey) ||
            string.IsNullOrWhiteSpace(subscriptionKey))
        {
            throw new InvoicingException(
                "PowerOffice credentials not configured for this organization. " +
                $"Please configure {PowerOfficeConstants.ApplicationKey}, {PowerOfficeConstants.ClientKey} " +
                $"and {PowerOfficeConstants.SubscriptionKey} in organization settings.");
        }

        return new PowerOfficeClient(
            _httpClientFactory.CreateClient(PowerOfficeClient.HttpClientName),
            new PowerOfficeOptions { Environment = await ResolveEnvironmentAsync() },
            _tokens,
            new PowerOfficeCredentials(appKey.Trim(), clientKey.Trim(), subscriptionKey.Trim()));
    }

    private async Task<PowerOfficeEnvironment> ResolveEnvironmentAsync()
    {
        var configured = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.EnvironmentKey);

        // No default: the keys only work in their own environment, so it has to be named.
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvoicingException(
                $"{PowerOfficeConstants.EnvironmentKey} is not set. Set it to Production or Demo in organization settings.");
        }


        return Enum.TryParse<PowerOfficeEnvironment>(configured.Trim(), ignoreCase: true, out var environment)
               && Enum.IsDefined(environment)
            ? environment
            : throw new InvoicingException(
                $"{PowerOfficeConstants.EnvironmentKey} must be Production or Demo, not '{configured}'.");
    }

    // Existing products are left as they are, including their sales account.
    private async Task CreateProductsIfNotExistsAsync(PowerOfficeClient client, InvoiceInfo info)
    {
        foreach (var line in ProductLines(info.Lines))
        {
            var found = await FindProductAsync(client, line);
            if (found.State == ProductSetupState.Missing)
            {
                await CreateProductAsync(client, line, found.SalesAccount!.Value);
            }
        }
    }

    private static IEnumerable<InvoiceLine> ProductLines(IEnumerable<InvoiceLine> lines) =>
        lines.Where(l => l.Type == InvoiceLineType.Product && !string.IsNullOrWhiteSpace(l.ProductCode))
            .DistinctBy(l => l.ProductCode, StringComparer.OrdinalIgnoreCase);

    // A missing product gets the line's sales account, else the organization default.
    private async Task<ProductSetup> FindProductAsync(PowerOfficeClient client, InvoiceLine line)
    {
        var existing = await client.FindProductByCodeAsync(line.ProductCode);
        return existing != null
            ? new ProductSetup(line.ProductCode, (int?)existing.StandardSalesAccount, ProductSetupState.Exists)
            : new ProductSetup(line.ProductCode, line.SalesAccount ?? await ResolveDefaultSalesAccountAsync(),
                ProductSetupState.Missing);
    }

    private async Task CreateProductAsync(PowerOfficeClient client, InvoiceLine line, int salesAccount)
    {
        await client.CreateProductAsync(PowerOfficeInvoiceMapper.CreateProduct(line, salesAccount));
        _logger.LogInformation("PowerOffice product {ProductCode} created with sales account {SalesAccount}",
            line.ProductCode, salesAccount);
    }

    public Task<InvoicingSetup?> GetSetupAsync(InvoicingSetupRequest request) => SetupAsync(request, false);

    public Task<InvoicingSetup?> EnsureSetupAsync(InvoicingSetupRequest request) => SetupAsync(request, true);

    // Null when the organization has no PowerOffice keys at all.
    private async Task<InvoicingSetup?> SetupAsync(InvoicingSetupRequest request, bool create)
    {
        if (!await AnyCredentialSetAsync())
        {
            return null;
        }

        var client = await GetClientAsync();
        var project = await ProjectSetupAsync(client, request, create);
        var products = new List<ProductSetup>();
        foreach (var line in ProductLines(request.Products))
        {
            products.Add(await ProductSetupAsync(client, line, create));
        }

        return new InvoicingSetup("PowerOffice", project, products);
    }

    private async Task<ProductSetup> ProductSetupAsync(PowerOfficeClient client, InvoiceLine line, bool create)
    {
        ProductSetup found;
        try
        {
            found = await FindProductAsync(client, line);
        }
        catch (Exception ex) when (ex is PowerOfficeApiException or HttpRequestException)
        {
            _logger.LogWarning(ex, "Could not look up PowerOffice product {ProductCode}", line.ProductCode);
            throw new InvoicingException($"Products could not be checked in PowerOffice{StatusOf(ex)}.", ex);
        }

        if (!create || found.State == ProductSetupState.Exists)
        {
            return found;
        }

        try
        {
            await CreateProductAsync(client, line, found.SalesAccount!.Value);
            return found with { State = ProductSetupState.Exists, Created = true };
        }
        catch (Exception ex) when (ex is PowerOfficeApiException or HttpRequestException)
        {
            _logger.LogWarning(ex, "Could not create PowerOffice product {ProductCode}", line.ProductCode);
            return found with { Message = $"The product could not be created in PowerOffice{StatusOf(ex)}." };
        }
    }

    // Projects need the Project_Full role, so a refusal is reported rather than thrown.
    private async Task<ProjectSetup> ProjectSetupAsync(PowerOfficeClient client, InvoicingSetupRequest request,
        bool create)
    {
        var code = string.IsNullOrWhiteSpace(request.ProjectCode) ? null : request.ProjectCode.Trim();
        if (request.Event == null || !await CreateProjectsEnabledAsync())
        {
            return new ProjectSetup(ProjectSetupState.Disabled, code, null);
        }

        var wanted = await WantedProjectAsync(request.Event, code);
        var store = new PowerOfficeProjectStore(client);
        try
        {
            if (create)
            {
                var sync = await ProjectSynchronizer.EnsureAsync(store, wanted);
                _logger.LogInformation("PowerOffice project {ProjectCode} for event {EventId}: created {Created}",
                    sync.Project.Code, request.Event.Id, sync.Created);
                return new ProjectSetup(ProjectSetupState.Exists, sync.Project.Code, sync.Project.Name,
                    Created: sync.Created);
            }

            var found = await store.FindAsync(wanted.Code);
            return found == null
                ? new ProjectSetup(ProjectSetupState.Missing, wanted.Code, wanted.Name)
                : new ProjectSetup(ProjectSetupState.Exists, found.Code, found.Name);
        }
        catch (Exception ex) when (ex is PowerOfficeApiException or HttpRequestException or InvoicingException)
        {
            _logger.LogWarning(ex, "Could not check PowerOffice project {ProjectCode} for event {EventId}",
                wanted.Code, request.Event.Id);
            var denied = ex is PowerOfficeApiException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized };
            return new ProjectSetup(ProjectSetupState.Unavailable, wanted.Code, wanted.Name,
                denied
                    ? "PowerOffice does not give Eventuras access to projects (Project_Full)."
                    : $"Projects could not be checked in PowerOffice{StatusOf(ex)}.");
        }
    }

    private static string StatusOf(Exception ex) =>
        ex is PowerOfficeApiException api ? $" ({(int)api.StatusCode})" : "";

    private async Task<bool> AnyCredentialSetAsync()
    {
        foreach (var key in new[] { PowerOfficeConstants.ApplicationKey, PowerOfficeConstants.ClientKey, PowerOfficeConstants.SubscriptionKey })
        {
            if (!string.IsNullOrWhiteSpace(await _organizationSettingsAccessorService.GetOrganizationSettingByNameAsync(key)))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<int> ResolveDefaultSalesAccountAsync()
    {
        var configured = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.DefaultSalesAccountKey);

        if (string.IsNullOrWhiteSpace(configured))
        {
            return PowerOfficeConstants.FallbackSalesAccount;
        }

        if (int.TryParse(configured, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        _logger.LogWarning(
            "Invalid value {Value} configured for {Key}; falling back to {Fallback}.",
            configured, PowerOfficeConstants.DefaultSalesAccountKey, PowerOfficeConstants.FallbackSalesAccount);
        return PowerOfficeConstants.FallbackSalesAccount;
    }
}
