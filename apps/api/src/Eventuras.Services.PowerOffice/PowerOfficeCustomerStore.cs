#nullable enable annotations
using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;

namespace Eventuras.Services.PowerOffice;

/// <summary>PowerOffice customers behind the generic customer store, keyed by customer number.</summary>
internal sealed class PowerOfficeCustomerStore(PowerOfficeClient client) : IAccountingCustomerStore
{
    /// <summary>EHF was asked for, but PowerOffice refused it, so the customer kept or got email delivery.</summary>
    public bool EhfRejected { get; private set; }

    public async Task<AccountingCustomer?> FindAsync(CustomerDetails payer)
    {
        // An organization payer is matched on its organization number only. Falling back
        // to email would find the participant's private customer and bill the wrong party.
        PowerOfficeCustomer? customer = null;
        if (payer.VatNumber != null)
        {
            customer = PowerOfficeCustomerMapper.SelectOrganization(
                await client.GetCustomersByOrganizationNumberAsync(payer.VatNumber), payer.VatNumber);
        }
        else if (payer.Email != null)
        {
            var withEmail = await client.GetCustomersByEmailAsync(payer.Email);
            customer = PowerOfficeCustomerMapper.SelectPrivateCustomerByEmail(
                withEmail.Where(c => PowerOfficeCustomerMapper.HasEmail(c, payer.Email)));
        }

        return customer == null ? null : ToAccounting(customer);
    }

    public async Task<AccountingCustomer> CreateAsync(CustomerDetails payer)
    {
        var customer = PowerOfficeCustomerMapper.CreateCustomer(payer);
        try
        {
            return ToAccounting(await client.CreateCustomerAsync(customer));
        }
        catch (PowerOfficeApiException ex) when (IsEhfRejection(ex)
                                                 && customer.InvoiceDeliveryType == PowerOfficeInvoiceDeliveryType.EHF)
        {
            EhfRejected = true;
            customer.InvoiceDeliveryType = PowerOfficeInvoiceDeliveryType.PdfByEmail;
            return ToAccounting(await client.CreateCustomerAsync(customer));
        }
    }

    public async Task<AccountingCustomer> UpdateAsync(AccountingCustomer customer, CustomerDetails updated)
    {
        var number = long.Parse(customer.Id, CultureInfo.InvariantCulture);
        var existing = (await client.GetCustomersByNumberAsync(number)).FirstOrDefault(c => c.Number == number)
                       ?? throw new InvoicingException("The PowerOffice customer to update was not found.");

        var operations = PowerOfficeCustomerMapper.BuildPatch(existing, updated);
        if (operations.Count == 0)
        {
            return ToAccounting(existing);
        }

        var id = existing.Id ?? throw new InvoicingException("PowerOffice returned a customer without an id.");
        try
        {
            return ToAccounting(await client.PatchCustomerAsync(id, operations));
        }
        catch (PowerOfficeApiException ex) when (IsEhfRejection(ex)
                                                 && operations.Any(o => o.Path == DeliveryTypePath))
        {
            EhfRejected = true;
            var rest = operations.Where(o => o.Path != DeliveryTypePath).ToList();
            return rest.Count == 0 ? ToAccounting(existing) : ToAccounting(await client.PatchCustomerAsync(id, rest));
        }
    }

    private const string DeliveryTypePath = "/InvoiceDeliveryType";

    // v2 accepts EHF only for organization numbers registered in ELMA.
    private static bool IsEhfRejection(PowerOfficeApiException ex) =>
        ex.StatusCode == HttpStatusCode.BadRequest
        && ex.Message.Contains("not registered for EHF", StringComparison.OrdinalIgnoreCase);

    private static AccountingCustomer ToAccounting(PowerOfficeCustomer customer) =>
        new(customer.Number?.ToString(CultureInfo.InvariantCulture)
            ?? throw new InvoicingException("PowerOffice returned a customer without a number."),
            PowerOfficeCustomerMapper.ToDetails(customer));
}
