#nullable enable annotations
using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.Organizations.Settings;
using GoApi;
using GoApi.Common;
using GoApi.Core;
using GoApi.Core.Global;
using GoApi.Invoices;
using GoApi.Party;
using GoApi.Products;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.Services.PowerOffice;

public class PowerOfficeService : IInvoicingProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly IOptions<PowerOfficeOptions> _options;
    private readonly IOrganizationSettingsAccessorService _organizationSettingsAccessorService;
    private readonly PowerOfficeTokenCache _tokens;
    private Go _api;

    public PowerOfficeService(
        IOptions<PowerOfficeOptions> options,
        ILogger<PowerOfficeService> logger,
        IOrganizationSettingsAccessorService organizationSettingsAccessorService,
        IHttpClientFactory httpClientFactory,
        PowerOfficeTokenCache tokens)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));

        _logger = logger ?? throw
            new ArgumentNullException(nameof(logger));

        _organizationSettingsAccessorService = organizationSettingsAccessorService ?? throw
            new ArgumentNullException(nameof(organizationSettingsAccessorService));

        _options = options ?? throw
            new ArgumentNullException(nameof(options));
    }

    public bool AcceptPaymentProvider(PaymentProvider provider) =>
        provider is PaymentProvider.PowerOfficeEmailInvoice
            or PaymentProvider.PowerOfficeEHFInvoice;

    public async Task<InvoiceResult> CreateInvoiceAsync(InvoiceInfo info)
    {
        try
        {
            var api = await GetApiAsync();
            if (api.Client == null)
            {
                throw new InvoicingException("Did not find PowerOffice Client");
            }

            var result = new InvoiceResult();
            var sync = await CustomerSynchronizer.SyncAsync(
                new PowerOfficeCustomerStore(await GetClientAsync()), CustomerDetails.FromInvoice(info), PolicyFor(info));
            result.CustomerSync = sync;
            _logger.LogInformation(
                "PowerOffice customer {CustomerCode}: created {Created}, differing fields {Fields}",
                sync.Customer.Id, sync.Created, string.Join(", ", sync.Changes.Select(c => c.Field)));

            await CreateProductsIfNotExistsAsync(info);

            var invoice = new OutgoingInvoice
            {
                Status = OutgoingInvoiceStatus.Draft,
                OrderDate = info.OrderDate?.ToDateTimeUnspecified(),
                ContractNo = info.OrderId,
                // "Deres ref." on the invoice: the reference the payer gave, else their contact person.
                CustomerReference = NullIfEmpty(info.CustomerInvoiceReference) ?? NullIfEmpty(info.CustomerContactName),
                CustomerCode = long.Parse(sync.Customer.Id, CultureInfo.InvariantCulture)
            };

            if (!string.IsNullOrWhiteSpace(info.ProjectCode))
            {
                invoice.ProjectCode = info.ProjectCode;
            }

            foreach (var line in info.Lines)
            {
                if (line.Type == InvoiceLineType.Text)
                {
                    invoice.OutgoingInvoiceLines.Add(
                        new OutgoingInvoiceLine { LineType = VoucherLineType.Text, Description = line.Description });
                }
                else
                {
                    var invoiceLine = new OutgoingInvoiceLine
                    {
                        LineType = VoucherLineType.Normal,
                        ProductCode = line.ProductCode,
                        Quantity = line.Quantity,
                        Description = line.Description,
                        UnitPrice = line.Price
                    };
                    invoice.OutgoingInvoiceLines.Add(invoiceLine);
                }
            }

            var outgoingInvoice = await api.OutgoingInvoice.SaveAsync(invoice);
            result.InvoiceId = outgoingInvoice.Id.ToString();
            return result;
        }
        catch (ApiFieldValidationException ex)
        {
            _logger.LogWarning(ex, "PowerOffice validation error");
            throw new InvoicingException($"Invoice validation failed: {ex.Message}", ex);
        }
    }

    public async Task<CustomerPreview> PreviewCustomerAsync(InvoiceInfo info)
    {
        return await CustomerSynchronizer.PreviewAsync(
            new PowerOfficeCustomerStore(await GetClientAsync()), CustomerDetails.FromInvoice(info), PolicyFor(info));
    }

    private static CustomerSyncPolicy PolicyFor(InvoiceInfo info) =>
        info.CustomerFieldsToUpdate == null
            ? CustomerSyncPolicy.Default
            : CustomerSyncPolicy.Overwrite(info.CustomerFieldsToUpdate);

    private async Task<PowerOfficeClient> GetClientAsync()
    {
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
            _options.Value,
            _tokens,
            new PowerOfficeCredentials(appKey.Trim(), clientKey.Trim(), subscriptionKey.Trim()));
    }

    private async Task<Go> GetApiAsync()
    {
        // Read per-organization PowerOffice settings from database
        var appKey = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.ApplicationKey);

        var clientKey = await _organizationSettingsAccessorService
            .GetOrganizationSettingByNameAsync(PowerOfficeConstants.ClientKey);

        if (string.IsNullOrWhiteSpace(appKey) || string.IsNullOrWhiteSpace(clientKey))
        {
            throw new InvoicingException(
                "PowerOffice credentials not configured for this organization. " +
                "Please configure POWER_OFFICE_APP_KEY and POWER_OFFICE_CLIENT_KEY in organization settings.");
        }

        return _api ??= await Go.CreateAsync(new AuthorizationSettings
        {
            ApplicationKey = appKey,
            ClientKey = clientKey,
            TokenStore = new BasicInMemoryTokenStore(),
            EndPointHost = new Settings.Host(_options.Value.Mode)
        });
    }

    private async Task CreateProductIfNotExistsAsync(InvoiceLine line)
    {
        var api = await GetApiAsync();
        var exists = api.Product.Get().FirstOrDefault(p => p.Code == line.ProductCode) != null;
        if (!exists)
        {
            var product = new Product
            {
                Code = line.ProductCode,
                Name = line.Description,
                Description = line.ProductDescription,
                SalesPrice = line.Price,
                SalesAccount = line.SalesAccount ?? await ResolveDefaultSalesAccountAsync()
            };
            await api.Product.SaveAsync(product);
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

    private async Task CreateProductsIfNotExistsAsync(InvoiceInfo info)
    {
        foreach (var line in info.Lines.Where(l => l.Type == InvoiceLineType.Product))
        {
            await CreateProductIfNotExistsAsync(line);
        }
    }

    private static string? NullIfEmpty(string? value) => PowerOfficeCustomerMapper.NullIfEmpty(value);
}
