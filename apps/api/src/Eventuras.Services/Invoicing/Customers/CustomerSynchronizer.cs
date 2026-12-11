#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Eventuras.Services.Invoicing.Customers;

/// <summary>A customer in an accounting system, by its id there.</summary>
public sealed record AccountingCustomer(string Id, CustomerDetails Details);

/// <summary>Customer lookup and upkeep in one accounting system, such as PowerOffice.</summary>
public interface IAccountingCustomerStore
{
    /// <summary>The customer an invoice to this payer goes to, or null if there is none.</summary>
    Task<AccountingCustomer?> FindAsync(CustomerDetails payer);

    Task<AccountingCustomer> CreateAsync(CustomerDetails payer);

    Task<AccountingCustomer> UpdateAsync(AccountingCustomer customer, CustomerDetails updated);
}

public sealed record CustomerSyncResult(
    AccountingCustomer Customer,
    bool Created,
    IReadOnlyList<CustomerFieldChange> Changes);

/// <summary>Finds or creates the payer's customer, and brings it in line with Eventuras.</summary>
public static class CustomerSynchronizer
{
    public static async Task<CustomerSyncResult> SyncAsync(
        IAccountingCustomerStore store, CustomerDetails payer, CustomerSyncPolicy policy)
    {
        var existing = await store.FindAsync(payer);
        if (existing == null)
        {
            return new CustomerSyncResult(await store.CreateAsync(payer), true, []);
        }

        var (updated, changes) = CustomerReconciler.Reconcile(existing.Details, payer, policy);
        var customer = changes.Any(c => c.Applied)
            ? await store.UpdateAsync(existing, updated)
            : existing;

        return new CustomerSyncResult(customer, false, changes);
    }
}
