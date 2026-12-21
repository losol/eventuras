#nullable enable

using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.Services.Invoicing;
using Eventuras.TestAbstractions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Invoices;

public class InvoicePaymentStatusTests : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private readonly FakeProvider _provider = new();
    private readonly WebApplicationFactory<Program> _factory;

    public InvoicePaymentStatusTests(CustomWebApiApplicationFactory<Program> factory) =>
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IInvoicingProvider>();
            services.AddSingleton<IInvoicingProvider>(_provider);
        }));

    private static string Url(int invoiceId, int? orgId = null) =>
        $"/v3/invoices/{invoiceId}/payment-status/refresh" + (orgId == null ? "" : $"?orgId={orgId}");

    private sealed class Seeded : IDisposable
    {
        public required IDisposableEntity<Organization> Org { get; init; }
        public required IDisposableEntity<EventInfo> Event { get; init; }
        public required IDisposableEntity<ApplicationUser> User { get; init; }
        public required IDisposableEntity<Registration> Registration { get; init; }
        public required Order Order { get; init; }
        public required Invoice Invoice { get; init; }

        public void Dispose()
        {
            Registration.Dispose();
            User.Dispose();
            Event.Dispose();
            Org.Dispose();
        }
    }

    private async Task<Seeded> SeedAsync(TestServiceScope scope, bool paid = false)
    {
        var org = await scope.CreateOrganizationAsync();
        var evt = await scope.CreateEventAsync(organization: org.Entity);
        var user = await scope.CreateUserAsync();
        var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        var product = await scope.CreateProductAsync(evt.Entity);
        var order = (await scope.CreateOrderAsync(registration.Entity, product.Entity,
            status: Order.OrderStatus.Invoiced,
            paymentProvider: PaymentMethod.PaymentProvider.PowerOfficeEmailInvoice)).Entity;
        var invoice = new Invoice { ExternalInvoiceId = Guid.NewGuid().ToString(), Paid = paid };
        order.Invoice = invoice;
        scope.Db.Invoices.Add(invoice);
        await scope.Db.SaveChangesAsync();
        return new Seeded
        {
            Org = org,
            Event = evt,
            User = user,
            Registration = registration,
            Order = order,
            Invoice = invoice
        };
    }

    private async Task<HttpClient> OrgAdminAsync(TestServiceScope scope, Organization org)
    {
        var admin = await scope.CreateUserAsync(role: Roles.Admin);
        await scope.CreateOrganizationMemberAsync(admin.Entity, org, role: Roles.Admin);
        return _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
    }

    private async Task<(Invoice Invoice, string[] Events)> ReloadAsync(Seeded seeded)
    {
        using var scope = _factory.Services.NewTestScope();
        var invoice = await scope.Db.Invoices.AsNoTracking().SingleAsync(i => i.InvoiceId == seeded.Invoice.InvoiceId);
        var events = await scope.Db.BusinessEvents.AsNoTracking()
            .Where(e => e.SubjectUuid == seeded.Order.Uuid && e.EventType.StartsWith("invoice.payment."))
            .Select(e => e.EventType).ToArrayAsync();
        return (invoice, events);
    }

    [Fact]
    public async Task Should_Require_Auth()
    {
        var response = await _factory.CreateClient().PostAsync(Url(1), null);

        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Be_Forbidden_For_Admin_Of_Other_Organization()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope);
        using var otherOrg = await scope.CreateOrganizationAsync();
        var client = await OrgAdminAsync(scope, otherOrg.Entity);
        _provider.Status = new InvoicePaymentStatus(InvoicePaymentState.Paid);

        var response = await client.PostAsync(Url(seeded.Invoice.InvoiceId, otherOrg.Entity.OrganizationId), null);

        response.CheckForbidden();
        Assert.False((await ReloadAsync(seeded)).Invoice.Paid);
        Assert.Equal(0, _provider.Calls);
    }

    [Fact]
    public async Task Should_Be_Forbidden_For_A_Regular_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope);
        var client = _factory.CreateClient().AuthenticatedAs(seeded.User.Entity);

        var response = await client.PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Mark_The_Invoice_Paid_For_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope);
        var client = await OrgAdminAsync(scope, seeded.Org.Entity);
        _provider.Status = new InvoicePaymentStatus(InvoicePaymentState.Paid, "10003", 0m,
            new NodaTime.LocalDate(2027, 1, 1));

        var response = await client.PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("Paid", body.GetProperty("status").GetString());
        Assert.True(body.GetProperty("paid").GetBoolean());
        Assert.Equal("10003", body.GetProperty("invoiceNo").GetString());
        Assert.Equal(0m, body.GetProperty("outstandingAmount").GetDecimal());
        Assert.Equal("2027-01-01", body.GetProperty("dueDate").GetString());
        Assert.True(body.TryGetProperty("checkedAt", out _));

        var (invoice, events) = await ReloadAsync(seeded);
        Assert.True(invoice.Paid);
        Assert.Equal(["invoice.payment.paid"], events);
    }

    [Fact]
    public async Task Should_Refresh_For_System_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope);
        _provider.Status = new InvoicePaymentStatus(InvoicePaymentState.Unpaid, "10003", 150m);

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("Unpaid", body.GetProperty("status").GetString());
        Assert.False(body.GetProperty("paid").GetBoolean());
        Assert.Equal(150m, body.GetProperty("outstandingAmount").GetDecimal());
        Assert.Empty((await ReloadAsync(seeded)).Events);
    }

    [Fact]
    public async Task Should_Refuse_When_Another_Organization_Is_Selected_For_System_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope);
        using var otherOrg = await scope.CreateOrganizationAsync();
        _provider.Status = new InvoicePaymentStatus(InvoicePaymentState.Paid);

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(seeded.Invoice.InvoiceId, otherOrg.Entity.OrganizationId), null);

        response.CheckBadRequest();
        Assert.Equal(0, _provider.Calls);
    }

    [Fact]
    public async Task Should_Mark_A_Paid_Invoice_Unpaid_When_The_Accounting_System_Reports_A_Balance()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope, paid: true);
        _provider.Status = new InvoicePaymentStatus(InvoicePaymentState.Unpaid, "10003", 150m);

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        response.CheckOk();
        var (invoice, events) = await ReloadAsync(seeded);
        Assert.False(invoice.Paid);
        Assert.Equal(["invoice.payment.unpaid"], events);
    }

    [Theory]
    [InlineData(InvoicePaymentState.Credited, "invoice.payment.credited")]
    [InlineData(InvoicePaymentState.WrittenOff, "invoice.payment.writtenoff")]
    [InlineData(InvoicePaymentState.Reversed, "invoice.payment.reversed")]
    public async Task Should_Mark_A_Paid_Invoice_Unpaid_When_Settled_Without_A_Payment(InvoicePaymentState state,
        string eventType)
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope, paid: true);
        _provider.Status = new InvoicePaymentStatus(state, "10003", 0m);

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(state.ToString(), body.GetProperty("status").GetString());
        Assert.False(body.GetProperty("paid").GetBoolean());
        var (invoice, events) = await ReloadAsync(seeded);
        Assert.False(invoice.Paid);
        Assert.Equal([eventType], events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_Keep_The_Paid_Flag_And_Record_Settled_When_Nothing_Is_Outstanding(bool paid)
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope, paid: paid);
        var client = await OrgAdminAsync(scope, seeded.Org.Entity);
        _provider.Status = new InvoicePaymentStatus(InvoicePaymentState.Settled, "10003", 0m);

        (await client.PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null)).CheckOk();
        var response = await client.PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("Settled", body.GetProperty("status").GetString());
        Assert.Equal(paid, body.GetProperty("paid").GetBoolean());
        var (invoice, events) = await ReloadAsync(seeded);
        Assert.Equal(paid, invoice.Paid);
        Assert.Equal(["invoice.payment.settled"], events);
    }

    [Fact]
    public async Task Should_Record_Credited_Once_For_An_Unpaid_Invoice()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope);
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        _provider.Status = new InvoicePaymentStatus(InvoicePaymentState.Credited, "10003", 0m);

        (await client.PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null)).CheckOk();
        (await client.PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null)).CheckOk();

        var (invoice, events) = await ReloadAsync(seeded);
        Assert.False(invoice.Paid);
        Assert.Equal(["invoice.payment.credited"], events);
    }

    [Theory]
    [InlineData(InvoicePaymentState.NotSent)]
    [InlineData(InvoicePaymentState.Unknown)]
    public async Task Should_Keep_Paid_When_The_Invoice_Is_Not_Sent_Or_Unknown(InvoicePaymentState state)
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope, paid: true);
        _provider.Status = new InvoicePaymentStatus(state, Message: "why");

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(state.ToString(), body.GetProperty("status").GetString());
        Assert.True(body.GetProperty("paid").GetBoolean());
        var (invoice, events) = await ReloadAsync(seeded);
        Assert.True(invoice.Paid);
        Assert.Empty(events);
    }

    [Fact]
    public async Task Should_Return_BadRequest_When_The_Provider_Does_Not_Report_Payment_Status()
    {
        using var scope = _factory.Services.NewTestScope();
        using var seeded = await SeedAsync(scope);
        _provider.Status = null;

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(seeded.Invoice.InvoiceId, seeded.Org.Entity.OrganizationId), null);

        await response.CheckBadRequestAsync("does not report payment status");
    }

    [Fact]
    public async Task Should_Return_NotFound_For_Unknown_Invoice()
    {
        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin().PostAsync(Url(987654), null);

        response.CheckNotFound();
    }

    private sealed class FakeProvider : IInvoicingProvider
    {
        public InvoicePaymentStatus? Status { get; set; }
        public int Calls { get; private set; }

        public bool AcceptPaymentProvider(PaymentMethod.PaymentProvider provider) => true;

        public Task<InvoiceResult> CreateInvoiceAsync(InvoiceInfo info) => throw new NotSupportedException();

        public Task<InvoicePaymentStatus> GetPaymentStatusAsync(Invoice invoice)
        {
            Calls++;
            return Task.FromResult(Status!);
        }
    }
}
