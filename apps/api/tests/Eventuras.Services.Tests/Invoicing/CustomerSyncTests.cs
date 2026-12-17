#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing.Customers;
using Xunit;

namespace Eventuras.Services.Tests.Invoicing;

public class CustomerSyncTests
{
    private static readonly CustomerAddress Oslo = new("Storgata 1", "0155", "Oslo", "NO");
    private static readonly CustomerAddress Bergen = new("Bryggen 2", "5003", "Bergen", "NO");

    private static CustomerDetails Person(string name = "Kari Nordmann", string? email = "kari@example.com",
        CustomerAddress? address = null) =>
        new(name, email, null, address ?? Oslo, InvoiceDelivery.Email);

    private static CustomerDetails Organization(string? email = "post@firma.example",
        CustomerAddress? address = null, InvoiceDelivery delivery = InvoiceDelivery.Ehf) =>
        new("Firma AS", email, "974760673", address ?? Oslo, delivery);

    [Fact]
    public void Should_Report_Nothing_When_Only_Case_And_Whitespace_Differ()
    {
        var current = Person(name: "kari nordmann ", email: "KARI@example.com");

        var (result, changes) = CustomerReconciler.Reconcile(current, Person(), CustomerSyncPolicy.Default);

        Assert.Empty(changes);
        Assert.Same(current, result);
    }

    [Fact]
    public void Should_Report_But_Keep_A_Persons_Differing_Fields_By_Default()
    {
        var current = Person(name: "Kari Hansen", address: Bergen);

        var (result, changes) = CustomerReconciler.Reconcile(current, Person(), CustomerSyncPolicy.Default);

        Assert.Equal([CustomerField.Name, CustomerField.Address], changes.Select(c => c.Field));
        Assert.All(changes, c => Assert.False(c.Applied));
        Assert.Same(current, result);
    }

    [Fact]
    public void Should_Overwrite_A_Persons_Fields_When_Chosen()
    {
        var (result, changes) = CustomerReconciler.Reconcile(Person(name: "Kari Hansen", address: Bergen), Person(),
            CustomerSyncPolicy.Overwrite([CustomerField.Name, CustomerField.Address]));

        Assert.All(changes, c => Assert.True(c.Applied));
        Assert.Equal(Person(), result);
    }

    [Fact]
    public void Should_Report_But_Keep_Differing_Fields_When_Payer_Is_An_Organization()
    {
        var current = Organization(email: "faktura@firma.example", address: Bergen, delivery: InvoiceDelivery.Email);

        var (result, changes) = CustomerReconciler.Reconcile(current, Organization(), CustomerSyncPolicy.Default);

        Assert.Equal([CustomerField.Email, CustomerField.Address, CustomerField.Delivery],
            changes.Select(c => c.Field));
        Assert.All(changes, c => Assert.False(c.Applied));
        Assert.Same(current, result);
    }

    [Fact]
    public void Should_Fill_Empty_Fields_When_Payer_Is_An_Organization()
    {
        var current = Organization(email: null, address: new CustomerAddress(null, null, null, "NO"));

        var (result, changes) = CustomerReconciler.Reconcile(current, Organization(), CustomerSyncPolicy.Default);

        Assert.All(changes, c => Assert.True(c.Applied));
        Assert.Equal(Organization(), result);
    }

    [Fact]
    public void Should_Keep_Values_When_The_Payer_Left_Them_Empty()
    {
        var wanted = Person(email: null, address: new CustomerAddress(null, null, null, "NO"));

        var (_, changes) = CustomerReconciler.Reconcile(Person(), wanted, CustomerSyncPolicy.Default);

        Assert.Empty(changes);
    }

    [Fact]
    public void Should_Show_Both_Values_For_A_Differing_Field()
    {
        var (_, changes) = CustomerReconciler.Reconcile(
            Person(address: Bergen), Person(), CustomerSyncPolicy.Default);

        var address = Assert.Single(changes);
        Assert.Equal("Bryggen 2, 5003 Bergen, NO", address.Current);
        Assert.Equal("Storgata 1, 0155 Oslo, NO", address.Wanted);
    }

    [Fact]
    public void Should_Overwrite_Only_The_Chosen_Fields()
    {
        var current = Organization(email: "faktura@firma.example", address: Bergen);

        var (result, changes) = CustomerReconciler.Reconcile(
            current, Organization(), CustomerSyncPolicy.Overwrite([CustomerField.Address]));

        Assert.True(changes.Single(c => c.Field == CustomerField.Address).Applied);
        Assert.False(changes.Single(c => c.Field == CustomerField.Email).Applied);
        Assert.Equal(Oslo, result.Address);
        Assert.Equal("faktura@firma.example", result.Email);
    }

    [Fact]
    public async Task Should_Preview_Without_Writing()
    {
        var store = new FakeStore(new AccountingCustomer("10003", Person(address: Bergen)));

        var preview = await CustomerSynchronizer.PreviewAsync(store, Person(), CustomerSyncPolicy.Default);

        Assert.True(preview.Exists);
        Assert.Equal([CustomerField.Address], preview.Changes.Select(c => c.Field));
        Assert.Null(store.Updated);
        Assert.Null(store.Created);
    }

    [Fact]
    public async Task Should_Create_The_Customer_When_None_Matches()
    {
        var store = new FakeStore(null);

        var sync = await CustomerSynchronizer.SyncAsync(store, Person(), CustomerSyncPolicy.Default);

        Assert.True(sync.Created);
        Assert.Equal(Person(), store.Created);
        Assert.Null(store.Updated);
    }

    [Fact]
    public async Task Should_Update_The_Customer_When_A_Change_Is_Applied()
    {
        var store = new FakeStore(new AccountingCustomer("10001", Person(address: Bergen)));

        var sync = await CustomerSynchronizer.SyncAsync(store, Person(),
            CustomerSyncPolicy.Overwrite([CustomerField.Address]));

        Assert.False(sync.Created);
        Assert.Equal(Person(), store.Updated);
        Assert.Equal("10001", sync.Customer.Id);
    }

    [Fact]
    public async Task Should_Not_Update_The_Customer_When_Differences_Are_Only_Reported()
    {
        var store = new FakeStore(new AccountingCustomer("10002", Organization(address: Bergen)));

        var sync = await CustomerSynchronizer.SyncAsync(store, Organization(), CustomerSyncPolicy.Default);

        Assert.Null(store.Updated);
        Assert.Equal([CustomerField.Address], sync.Changes.Select(c => c.Field));
    }

    private sealed class FakeStore(AccountingCustomer? existing) : IAccountingCustomerStore
    {
        public CustomerDetails? Created { get; private set; }
        public CustomerDetails? Updated { get; private set; }

        public Task<AccountingCustomer?> FindAsync(CustomerDetails payer) => Task.FromResult(existing);

        public Task<AccountingCustomer> CreateAsync(CustomerDetails payer)
        {
            Created = payer;
            return Task.FromResult(new AccountingCustomer("new", payer));
        }

        public Task<AccountingCustomer> UpdateAsync(AccountingCustomer customer, CustomerDetails updated)
        {
            Updated = updated;
            return Task.FromResult(customer with { Details = updated });
        }
    }
}
