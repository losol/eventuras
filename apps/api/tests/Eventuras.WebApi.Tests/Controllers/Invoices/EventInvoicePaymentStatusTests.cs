#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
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

public class EventInvoicePaymentStatusTests : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private readonly FakeProvider _provider = new();
    private readonly WebApplicationFactory<Program> _factory;

    public EventInvoicePaymentStatusTests(CustomWebApiApplicationFactory<Program> factory) =>
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IInvoicingProvider>();
            services.AddSingleton<IInvoicingProvider>(_provider);
        }));

    private static string Url(int eventId, int? orgId = null) =>
        $"/v3/events/{eventId}/invoices/payment-status/refresh" + (orgId == null ? "" : $"?orgId={orgId}");

    private async Task<Invoice> AddInvoiceAsync(TestServiceScope scope, EventInfo evt, Product product,
        string? externalId, bool paid = false)
    {
        var user = await scope.CreateUserAsync();
        var registration = await scope.CreateRegistrationAsync(evt, user.Entity);
        var order = (await scope.CreateOrderAsync(registration.Entity, product,
            status: Order.OrderStatus.Invoiced,
            paymentProvider: PaymentMethod.PaymentProvider.PowerOfficeEmailInvoice)).Entity;
        var invoice = new Invoice { ExternalInvoiceId = externalId!, Paid = paid };
        order.Invoice = invoice;
        scope.Db.Invoices.Add(invoice);
        await scope.Db.SaveChangesAsync();
        return invoice;
    }

    private async Task<HttpClient> OrgAdminAsync(TestServiceScope scope, Organization org)
    {
        var admin = await scope.CreateUserAsync(role: Roles.Admin);
        await scope.CreateOrganizationMemberAsync(admin.Entity, org, role: Roles.Admin);
        return _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
    }

    private async Task<bool> PaidAsync(int invoiceId)
    {
        using var scope = _factory.Services.NewTestScope();
        return (await scope.Db.Invoices.AsNoTracking().SingleAsync(i => i.InvoiceId == invoiceId)).Paid;
    }

    private static JsonElement Item(JsonElement body, int invoiceId) =>
        body.GetProperty("invoices").EnumerateArray().Single(i => i.GetProperty("invoiceId").GetInt32() == invoiceId);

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
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var product = await scope.CreateProductAsync(evt.Entity);
        var invoice = await AddInvoiceAsync(scope, evt.Entity, product.Entity, Guid.NewGuid().ToString());
        using var otherOrg = await scope.CreateOrganizationAsync();
        var client = await OrgAdminAsync(scope, otherOrg.Entity);
        _provider.Reset();
        _provider.Statuses[invoice.ExternalInvoiceId] = new InvoicePaymentStatus(InvoicePaymentState.Paid);

        var response = await client.PostAsync(Url(evt.Entity.EventInfoId, otherOrg.Entity.OrganizationId), null);

        response.CheckForbidden();
        Assert.Equal(0, _provider.Calls);
        Assert.False(await PaidAsync(invoice.InvoiceId));
    }

    [Fact]
    public async Task Should_Be_Forbidden_For_A_Regular_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var user = await scope.CreateUserAsync();
        _provider.Reset();

        var response = await _factory.CreateClient().AuthenticatedAs(user.Entity)
            .PostAsync(Url(evt.Entity.EventInfoId, org.Entity.OrganizationId), null);

        response.CheckForbidden();
        Assert.Equal(0, _provider.Calls);
    }

    [Fact]
    public async Task Should_Refuse_When_Another_Organization_Is_Selected_For_System_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var otherOrg = await scope.CreateOrganizationAsync();
        _provider.Reset();

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(evt.Entity.EventInfoId, otherOrg.Entity.OrganizationId), null);

        response.CheckBadRequest();
        Assert.Equal(0, _provider.Calls);
    }

    [Fact]
    public async Task Should_Return_NotFound_For_Unknown_Event()
    {
        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin().PostAsync(Url(987654), null);

        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Refresh_All_Sent_Invoices_And_Count_Failures_For_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var otherEvt = await scope.CreateEventAsync(organization: org.Entity);
        using var product = await scope.CreateProductAsync(evt.Entity);
        using var otherProduct = await scope.CreateProductAsync(otherEvt.Entity);
        var failing = await AddInvoiceAsync(scope, evt.Entity, product.Entity, "ext-fail");
        var paid = await AddInvoiceAsync(scope, evt.Entity, product.Entity, Guid.NewGuid().ToString());
        var unpaid = await AddInvoiceAsync(scope, evt.Entity, product.Entity, Guid.NewGuid().ToString());
        var credited = await AddInvoiceAsync(scope, evt.Entity, product.Entity, Guid.NewGuid().ToString(), paid: true);
        var settled = await AddInvoiceAsync(scope, evt.Entity, product.Entity, Guid.NewGuid().ToString(), paid: true);
        var notSent = await AddInvoiceAsync(scope, evt.Entity, product.Entity, null);
        var blank = await AddInvoiceAsync(scope, evt.Entity, product.Entity, " ");
        var otherEvent = await AddInvoiceAsync(scope, otherEvt.Entity, otherProduct.Entity,
            Guid.NewGuid().ToString());
        var client = await OrgAdminAsync(scope, org.Entity);
        _provider.Reset();
        _provider.Failing.Add("ext-fail");
        _provider.Statuses[paid.ExternalInvoiceId] = new InvoicePaymentStatus(InvoicePaymentState.Paid, "10001", 0m);
        _provider.Statuses[unpaid.ExternalInvoiceId] =
            new InvoicePaymentStatus(InvoicePaymentState.Unpaid, "10002", 150m);
        _provider.Statuses[credited.ExternalInvoiceId] =
            new InvoicePaymentStatus(InvoicePaymentState.Credited, "10003", 0m);
        _provider.Statuses[settled.ExternalInvoiceId] =
            new InvoicePaymentStatus(InvoicePaymentState.Settled, "10004", 0m);
        _provider.Statuses[otherEvent.ExternalInvoiceId] = new InvoicePaymentStatus(InvoicePaymentState.Paid);

        var response = await client.PostAsync(Url(evt.Entity.EventInfoId, org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5, body.GetProperty("checked").GetInt32());
        Assert.Equal(3, body.GetProperty("changed").GetInt32());
        Assert.Equal(1, body.GetProperty("paid").GetInt32());
        Assert.Equal(1, body.GetProperty("unpaid").GetInt32());
        Assert.Equal(1, body.GetProperty("credited").GetInt32());
        Assert.Equal(0, body.GetProperty("writtenOff").GetInt32());
        Assert.Equal(1, body.GetProperty("settled").GetInt32());
        Assert.Equal(1, body.GetProperty("failed").GetInt32());
        Assert.True(body.TryGetProperty("checkedAt", out _));
        Assert.Equal(5, body.GetProperty("invoices").GetArrayLength());

        var failed = Item(body, failing.InvoiceId);
        Assert.Equal(JsonValueKind.Null, failed.GetProperty("status").ValueKind);
        Assert.Contains("provider down", failed.GetProperty("error").GetString());
        Assert.False(failed.GetProperty("changed").GetBoolean());

        var paidItem = Item(body, paid.InvoiceId);
        Assert.Equal("Paid", paidItem.GetProperty("status").GetString());
        Assert.Equal("10001", paidItem.GetProperty("invoiceNo").GetString());
        Assert.True(paidItem.GetProperty("paid").GetBoolean());
        Assert.True(paidItem.GetProperty("changed").GetBoolean());
        Assert.Equal(JsonValueKind.Null, paidItem.GetProperty("error").ValueKind);

        Assert.False(Item(body, unpaid.InvoiceId).GetProperty("changed").GetBoolean());
        Assert.False(Item(body, credited.InvoiceId).GetProperty("paid").GetBoolean());
        Assert.Equal("Settled", Item(body, settled.InvoiceId).GetProperty("status").GetString());
        Assert.True(Item(body, settled.InvoiceId).GetProperty("paid").GetBoolean());

        Assert.True(await PaidAsync(paid.InvoiceId));
        Assert.False(await PaidAsync(unpaid.InvoiceId));
        Assert.False(await PaidAsync(credited.InvoiceId));
        Assert.True(await PaidAsync(settled.InvoiceId));
        Assert.False(await PaidAsync(otherEvent.InvoiceId));
        Assert.DoesNotContain(notSent.InvoiceId, _provider.InvoiceIds);
        Assert.DoesNotContain(blank.InvoiceId, _provider.InvoiceIds);
        Assert.DoesNotContain(otherEvent.InvoiceId, _provider.InvoiceIds);
        Assert.Equal(5, _provider.Calls);
    }

    [Fact]
    public async Task Should_Check_An_Invoice_With_Several_Orders_Of_The_Event_Once_For_System_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var product = await scope.CreateProductAsync(evt.Entity);
        var invoice = await AddInvoiceAsync(scope, evt.Entity, product.Entity, Guid.NewGuid().ToString());
        var user = await scope.CreateUserAsync();
        var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        var second = (await scope.CreateOrderAsync(registration.Entity, product.Entity,
            status: Order.OrderStatus.Invoiced,
            paymentProvider: PaymentMethod.PaymentProvider.PowerOfficeEmailInvoice)).Entity;
        second.InvoiceId = invoice.InvoiceId;
        await scope.Db.SaveChangesAsync();
        _provider.Reset();
        _provider.Statuses[invoice.ExternalInvoiceId] = new InvoicePaymentStatus(InvoicePaymentState.Paid);

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(evt.Entity.EventInfoId, org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("checked").GetInt32());
        Assert.Equal(1, _provider.Calls);
        Assert.True(await PaidAsync(invoice.InvoiceId));
    }

    private sealed class FakeProvider : IInvoicingProvider
    {
        public Dictionary<string, InvoicePaymentStatus> Statuses { get; } = new();
        public HashSet<string> Failing { get; } = new();
        public List<int> InvoiceIds { get; } = new();
        public int Calls => InvoiceIds.Count;

        public void Reset()
        {
            Statuses.Clear();
            Failing.Clear();
            InvoiceIds.Clear();
        }

        public bool AcceptPaymentProvider(PaymentMethod.PaymentProvider provider) => true;

        public Task<InvoiceResult> CreateInvoiceAsync(InvoiceInfo info) => throw new NotSupportedException();

        public Task<InvoicePaymentStatus> GetPaymentStatusAsync(Invoice invoice)
        {
            InvoiceIds.Add(invoice.InvoiceId);
            if (Failing.Contains(invoice.ExternalInvoiceId))
            {
                throw new InvoicingException("provider down");
            }

            return Task.FromResult(Statuses.TryGetValue(invoice.ExternalInvoiceId, out var status)
                ? status
                : new InvoicePaymentStatus(InvoicePaymentState.Unknown, Message: "not stubbed"));
        }
    }
}
