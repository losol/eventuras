#nullable enable annotations
using System;
using System.Globalization;
using System.Linq;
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
        return result;
    }

    // A code someone set on the event is never replaced, and a failure leaves the invoice without a project.
    private async Task<ProjectSyncResult?> EnsureEventProjectAsync(PowerOfficeClient client, InvoiceInfo info,
        InvoiceResult result)
    {
        if (!string.IsNullOrWhiteSpace(info.ProjectCode) || info.Event == null || !await CreateProjectsEnabledAsync())
        {
            return null;
        }

        var prefix = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.ProjectCodePrefixKey);
        var wanted = ProjectSynchronizer.ForEvent(info.Event, prefix);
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

    private async Task<bool> CreateProjectsEnabledAsync()
    {
        var configured = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.CreateProjectsKey);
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
                ? await client.GetLedgerEntriesByMatchIdAsync(outgoing.MatchId!.Value)
                : null;
            var status = PowerOfficePaymentStatusMapper.Map(outgoing, sentState, matched);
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
        var lines = info.Lines
            .Where(l => l.Type == InvoiceLineType.Product && !string.IsNullOrWhiteSpace(l.ProductCode))
            .DistinctBy(l => l.ProductCode, StringComparer.OrdinalIgnoreCase);

        foreach (var line in lines)
        {
            if (await client.FindProductByCodeAsync(line.ProductCode) != null)
            {
                continue;
            }

            var salesAccount = line.SalesAccount ?? await ResolveDefaultSalesAccountAsync();
            await client.CreateProductAsync(PowerOfficeInvoiceMapper.CreateProduct(line, salesAccount));
            _logger.LogInformation("PowerOffice product {ProductCode} created with sales account {SalesAccount}",
                line.ProductCode, salesAccount);
        }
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
