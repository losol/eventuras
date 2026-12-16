#nullable enable annotations
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;

namespace Eventuras.Services.PowerOffice;

/// <summary>PowerOffice customers behind the generic customer store, keyed by customer number.</summary>
internal sealed class PowerOfficeCustomerStore(PowerOfficeClient client) : IAccountingCustomerStore
{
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

    public async Task<AccountingCustomer> CreateAsync(CustomerDetails payer) =>
        ToAccounting(await client.CreateCustomerAsync(PowerOfficeCustomerMapper.CreateCustomer(payer)));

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
        return ToAccounting(await client.PatchCustomerAsync(id, operations));
    }

    private static AccountingCustomer ToAccounting(PowerOfficeCustomer customer) =>
        new(customer.Number?.ToString(CultureInfo.InvariantCulture)
            ?? throw new InvoicingException("PowerOffice returned a customer without a number."),
            PowerOfficeCustomerMapper.ToDetails(customer));
}
