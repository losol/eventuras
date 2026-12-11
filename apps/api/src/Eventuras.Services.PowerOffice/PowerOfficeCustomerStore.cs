#nullable enable annotations
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using GoApi;
using GoApi.Party;

namespace Eventuras.Services.PowerOffice;

/// <summary>PowerOffice customers behind the generic customer store, keyed by customer code.</summary>
internal sealed class PowerOfficeCustomerStore(Go api) : IAccountingCustomerStore
{
    public Task<AccountingCustomer?> FindAsync(CustomerDetails payer)
    {
        // An organization payer is matched on its organization number only. Falling back
        // to email would find the participant's private customer and bill the wrong party.
        var customer = payer.VatNumber != null
            ? api.Customer.Get().FirstOrDefault(c =>
                PowerOfficeCustomerMapper.NormalizeVatNumber(c.VatNumber) == payer.VatNumber)
            : payer.Email != null
                ? PowerOfficeCustomerMapper.SelectPrivateCustomerByEmail(
                    api.Customer.Get().Where(c => c.EmailAddress == payer.Email).ToList())
                : null;

        return Task.FromResult(customer == null ? null : ToAccounting(customer));
    }

    public async Task<AccountingCustomer> CreateAsync(CustomerDetails payer) =>
        ToAccounting(await api.Customer.SaveAsync(PowerOfficeCustomerMapper.CreateCustomer(payer)));

    public async Task<AccountingCustomer> UpdateAsync(AccountingCustomer customer, CustomerDetails updated)
    {
        var code = long.Parse(customer.Id, CultureInfo.InvariantCulture);
        var existing = api.Customer.Get().FirstOrDefault(c => c.Code == code)
                       ?? throw new InvoicingException("The PowerOffice customer to update was not found.");

        PowerOfficeCustomerMapper.Apply(existing, updated);
        return ToAccounting(await api.Customer.SaveAsync(existing));
    }

    private static AccountingCustomer ToAccounting(Customer customer) =>
        new(customer.Code?.ToString(CultureInfo.InvariantCulture)
            ?? throw new InvoicingException("PowerOffice returned a customer without a code."),
            PowerOfficeCustomerMapper.ToDetails(customer));
}
