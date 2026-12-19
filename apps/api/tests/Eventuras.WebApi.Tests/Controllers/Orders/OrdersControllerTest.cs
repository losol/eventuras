using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.TestAbstractions;
using Eventuras.WebApi.Controllers.v3.Orders;
using Eventuras.WebApi.Models;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Orders;

public class OrdersControllerTest : IClassFixture<CustomWebApiApplicationFactory<Program>>, IDisposable
{
    private readonly CustomWebApiApplicationFactory<Program> _factory;

    public OrdersControllerTest(CustomWebApiApplicationFactory<Program> factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

        Cleanup();
    }

    public void Dispose() => Cleanup();

    private void Cleanup()
    {
        using var scope = _factory.Services.NewTestScope();
        scope.Db.Orders.RemoveRange(scope.Db.Orders.ToArray());
        scope.Db.SaveChanges();
    }

    [Fact]
    public async Task List_Should_Require_Auth()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/v3/orders");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task List_Should_Return_Empty_List_If_No_Orders()
    {
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders");

        var json = await response.CheckOk().AsTokenAsync();
        json.CheckEmptyPaging();
    }

    [Fact]
    public async Task List_Should_Limit_Orders_For_Regular_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var otherEvent = await scope.CreateEventAsync();
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(evt.Entity, otherUser.Entity);
        using var r3 = await scope.CreateRegistrationAsync(otherEvent.Entity, otherUser.Entity);
        using var r4 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity);
        using var o3 = await scope.CreateOrderAsync(r3.Entity);
        using var o4 = await scope.CreateOrderAsync(r4.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.GetAsync("/v3/orders");

        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o4.Entity, o1.Entity);
    }

    [Fact]
    public async Task List_Should_Limit_Orders_For_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var otherEvent = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(otherEvent.Entity, user.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.GetAsync($"/v3/orders?orgId={org.Entity.OrganizationId}");

        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o1.Entity);
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task List_Should_Not_Limit_Orders_For_Power_Admin(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var otherEvent = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(otherEvent.Entity, user.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity);

        var client = _factory.CreateClient().Authenticated(role: role);
        var response = await client.GetAsync($"/v3/orders?orgId={org.Entity.OrganizationId}");

        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o2.Entity, o1.Entity);
    }

    [Fact]
    public async Task List_Should_Use_Sorting_And_Paging()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var o1 =
            await scope.CreateOrderAsync(r.Entity, time: SystemClock.Instance.Now().Minus(Duration.FromDays(1)));
        using var o2 =
            await scope.CreateOrderAsync(r.Entity, time: SystemClock.Instance.Now().Minus(Duration.FromDays(2)));
        using var o3 =
            await scope.CreateOrderAsync(r.Entity, time: SystemClock.Instance.Now().Minus(Duration.FromDays(3)));

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.GetAsync("/v3/orders?page=1&count=2");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging(1, 2, 3, (t, o) => t.CheckOrder(o), o1.Entity, o2.Entity);

        response = await client.GetAsync("/v3/orders?page=2&count=2");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging(2, 2, 3, (t, o) => t.CheckOrder(o), o3.Entity);
    }

    [Fact]
    public async Task List_Should_Support_User_Id_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(evt.Entity, otherUser.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity, user: user.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity, user: otherUser.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders?userId={user.Entity.Id}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o1.Entity);

        response = await client.GetAsync($"/v3/orders?userId={otherUser.Entity.Id}");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o2.Entity);
    }

    [Fact]
    public async Task List_Should_Support_Event_Id_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var otherEvent = await scope.CreateEventAsync();
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(otherEvent.Entity, user.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders?eventId={evt.Entity.EventInfoId}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o1.Entity);

        response = await client.GetAsync($"/v3/orders?eventId={otherEvent.Entity.EventInfoId}");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o2.Entity);
    }

    [Fact]
    public async Task List_Should_Support_Registration_Id_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(evt.Entity, otherUser.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity, user: user.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity, user: otherUser.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders?registrationId={r1.Entity.RegistrationId}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o1.Entity);

        response = await client.GetAsync($"/v3/orders?registrationId={r2.Entity.RegistrationId}");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o2.Entity);
    }

    [Fact]
    public async Task List_Should_Support_Status_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(evt.Entity, otherUser.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity, status: Order.OrderStatus.Verified);
        using var o2 = await scope.CreateOrderAsync(r2.Entity, status: Order.OrderStatus.Cancelled);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders?status=verified");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o1.Entity);

        response = await client.GetAsync("/v3/orders?status=cancelled");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o2.Entity);
    }

    [Fact]
    public async Task List_Should_Support_OrganizationId_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var u = await scope.CreateUserAsync();

        using var org1 = await scope.CreateOrganizationAsync();
        using var e1 = await scope.CreateEventAsync(organization: org1.Entity);
        using var r1 = await scope.CreateRegistrationAsync(e1.Entity, u.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity);

        using var org2 = await scope.CreateOrganizationAsync();
        using var e2 = await scope.CreateEventAsync(organization: org2.Entity);
        using var r2 = await scope.CreateRegistrationAsync(e2.Entity, u.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();

        var response = await client.GetAsync($"/v3/orders?organizationId={org1.Entity.OrganizationId}");
        var content = await response.CheckOkAndGetContentAsync<PageResponseDto<OrderDto>>();

        Assert.Contains(content.Data, o => o.OrderId == o1.Entity.OrderId);
        Assert.DoesNotContain(content.Data, o => o.OrderId == o2.Entity.OrderId);
    }

    [Fact]
    public async Task List_Should_Sort_Oldest_First_When_Not_Descending()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var o1 =
            await scope.CreateOrderAsync(r.Entity, time: SystemClock.Instance.Now().Minus(Duration.FromDays(1)));
        using var o2 =
            await scope.CreateOrderAsync(r.Entity, time: SystemClock.Instance.Now().Minus(Duration.FromDays(3)));
        using var o3 =
            await scope.CreateOrderAsync(r.Entity, time: SystemClock.Instance.Now().Minus(Duration.FromDays(2)));

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders?descending=false");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o2.Entity, o3.Entity, o1.Entity);

        response = await client.GetAsync("/v3/orders?descending=true");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o1.Entity, o3.Entity, o2.Entity);
    }

    [Fact]
    public async Task List_Should_Search_Customer_User_And_Event()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync(givenName: "Kari", familyName: "Nordmann",
            email: "kari.nordmann@example.com");
        using var other = await scope.CreateUserAsync(givenName: "Ola", familyName: "Hansen",
            email: "ola.hansen@example.com");
        using var evt = await scope.CreateEventAsync(title: "Fagdag Bodø");
        using var otherEvt = await scope.CreateEventAsync(title: "Sommerkurs");
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(otherEvt.Entity, other.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity);
        o2.Entity.CustomerName = "Acme Regnskap AS";
        o2.Entity.CustomerEmail = "faktura@acme.example";
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();

        async Task Check(string search, params Order[] expected)
        {
            var response = await client.GetAsync($"/v3/orders?search={Uri.EscapeDataString(search)}");
            var json = await response.CheckOk().AsTokenAsync();
            json.CheckPaging((t, o) => t.CheckOrder(o), expected);
        }

        await Check("kari nordmann", o1.Entity);
        await Check("NORDMANN@EXAMPLE", o1.Entity);
        await Check("  fagdag  ", o1.Entity);
        await Check("acme regnskap", o2.Entity);
        await Check("FAKTURA@", o2.Entity);
        await Check(o2.Entity.OrderId.ToString(), o2.Entity);
        await Check("example.com", o2.Entity, o1.Entity);
        await Check("%");
        await Check("_");
        await Check("no such order");
    }

    [Fact]
    public async Task List_Should_Search_Only_Within_Admin_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync(givenName: "Søkbar", familyName: "Person");
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var otherEvent = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var r1 = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(otherEvent.Entity, user.Entity);
        using var o1 = await scope.CreateOrderAsync(r1.Entity);
        using var o2 = await scope.CreateOrderAsync(r2.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.GetAsync($"/v3/orders?orgId={org.Entity.OrganizationId}&search=søkbar");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o1.Entity);

        response = await client.GetAsync(
            $"/v3/orders?orgId={org.Entity.OrganizationId}&search={o2.Entity.OrderId}");
        var content = await response.CheckOkAndGetContentAsync<PageResponseDto<OrderDto>>();
        Assert.DoesNotContain(content.Data, o => o.OrderId == o2.Entity.OrderId);
    }

    [Fact]
    public async Task List_Should_Support_Statuses_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        var now = SystemClock.Instance.Now();
        using var o1 = await scope.CreateOrderAsync(r.Entity, status: Order.OrderStatus.Verified,
            time: now.Minus(Duration.FromDays(3)));
        using var o2 = await scope.CreateOrderAsync(r.Entity, status: Order.OrderStatus.Invoiced,
            time: now.Minus(Duration.FromDays(2)));
        using var o3 = await scope.CreateOrderAsync(r.Entity, status: Order.OrderStatus.Cancelled,
            time: now.Minus(Duration.FromDays(1)));

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders?statuses=Verified&statuses=Invoiced");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o), o2.Entity, o1.Entity);
    }

    [Fact]
    public async Task List_Should_Reject_Too_Long_Search()
    {
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders?search={new string('a', 101)}");
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_Should_Support_Include_User_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(r.Entity, user: user.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o, checkUserNull: true), order.Entity);

        response = await client.GetAsync("/v3/orders?includeUser=false");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o, checkUserNull: true), order.Entity);

        response = await client.GetAsync("/v3/orders?includeUser=true");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o, true), order.Entity);
    }

    [Fact]
    public async Task List_Should_Support_Include_Registration_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(r.Entity, user: user.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o, checkRegistrationNull: true), order.Entity);

        response = await client.GetAsync("/v3/orders?includeRegistration=false");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o, checkRegistrationNull: true), order.Entity);

        response = await client.GetAsync("/v3/orders?includeRegistration=true");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o, checkRegistration: true), order.Entity);
    }

    [Fact]
    public async Task List_Should_Return_Full_Info()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var r = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(r.Entity, user: user.Entity,
            product: p.Entity, variant: v.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders?includeUser=true&includeRegistration=true");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckPaging((t, o) => t.CheckOrder(o,
            true, checkRegistration: true, checkItems: true), order.Entity);
    }

    [Fact]
    public async Task Cancel_Should_Require_Auth()
    {
        var client = _factory.CreateClient();
        var response = await client.DeleteAsync("/v3/orders/10001");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Cancel_Should_Return_NotFound_If_Order_Not_Exists()
    {
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.DeleteAsync("/v3/orders/10001");
        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Allow_To_Cancel_Own_Order()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.DeleteAsync($"/v3/orders/{order.Entity.OrderId}");
        response.CheckOk();

        await CheckOrderCancelledAsync(scope, order);
    }

    private static async Task CheckOrderCancelledAsync(TestServiceScope scope, IDisposableEntity<Order> order)
    {
        var updatedOrder = await scope.Db.Orders
            .AsNoTracking()
            .SingleAsync(o => o.OrderId == order.Entity.OrderId);

        Assert.Equal(Order.OrderStatus.Cancelled, updatedOrder.Status);
    }

    [Fact]
    public async Task Should_Not_Allow_To_Cancel_Someone_Elses_Order_For_Regular_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, otherUser.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.DeleteAsync($"/v3/orders/{order.Entity.OrderId}");
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Allow_To_Cancel_Order_For_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.DeleteAsync($"/v3/orders/{order.Entity.OrderId}?orgId={org.Entity.OrganizationId}");
        response.CheckOk();

        await CheckOrderCancelledAsync(scope, order);
    }

    [Fact]
    public async Task Should_Not_Allow_To_Cancel_Order_For_Org_Admin_Event_Related_To_Other_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.DeleteAsync($"/v3/orders/{order.Entity.OrderId}?orgId={org.Entity.OrganizationId}");
        response.CheckForbidden();
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task Should_Allow_To_Cancel_Any_Order_For_Power_Admin(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().Authenticated(role: role);
        var response = await client.DeleteAsync($"/v3/orders/{order.Entity.OrderId}");
        response.CheckOk();

        await CheckOrderCancelledAsync(scope, order);
    }

    [Fact]
    public async Task Get_Should_Require_Auth()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/v3/orders/10001");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Get_Should_Return_NotFound_If_Order_Not_Exists()
    {
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/orders/10001");
        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Return_Own_Order()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity);
    }

    [Fact]
    public async Task Should_Not_Return_Someone_Elses_Order_For_Regular_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, otherUser.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, user: otherUser.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}");
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Return_Order_Related_To_Admin_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?orgId={org.Entity.OrganizationId}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity);
    }

    [Fact]
    public async Task Should_Not_Return_Order_Not_Related_To_Admin_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?orgId={otherOrg.Entity.OrganizationId}");
        response.CheckForbidden();
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task Should_Return_Any_Order_For_Power_Admin(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().Authenticated(role: role);
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity);
    }

    [Fact]
    public async Task Get_Should_Support_IncludeUser_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity, checkUserNull: true);

        response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?includeUser=false");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity, checkUserNull: true);

        response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?includeUser=true");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity, true);
    }

    [Fact]
    public async Task Get_Should_Support_IncludeRegistration_Param()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity, checkRegistrationNull: true);

        response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?includeRegistration=false");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity, checkRegistrationNull: true);

        response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?includeRegistration=true");
        json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity, checkRegistration: true);
    }

    [Fact]
    public async Task Get_Should_Return_Max_Data()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response =
            await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?includeUser=true&includeRegistration=true");
        var json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(order.Entity, true, checkRegistration: true);
    }

    [Fact]
    public async Task Should_Return_Line_Price_Snapshot_When_Product_Price_Changed()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity, name: "Course day", price: 1000, vatPercent: 25);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, quantity: 2);

        p.Entity.Price = 1500;
        p.Entity.VatPercent = 0;
        p.Entity.Name = "Renamed product";
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}");
        var json = await response.CheckOk().AsTokenAsync();

        var line = json.GetValue<JsonElement>("items").EnumerateArray().Single();
        Assert.Equal(1000m, line.GetValue<decimal>("price"));
        Assert.Equal(25m, line.GetValue<decimal>("vatPercent"));
        Assert.Equal(2500m, line.GetValue<decimal>("lineTotal"));
        Assert.Equal("Course day", line.GetValue<string>("productName"));
        Assert.False(line.GetValue<bool>("isRefund"));

        Assert.Equal(2000m, json.GetValue<decimal>("totalExVat"));
        Assert.Equal(500m, json.GetValue<decimal>("vatTotal"));
        Assert.Equal(2500m, json.GetValue<decimal>("totalIncVat"));
    }

    [Fact]
    public async Task Should_Return_Customer_Snapshot_When_Getting_Order()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        order.Entity.CustomerName = "Acme AS";
        order.Entity.CustomerEmail = "invoice@acme.test";
        order.Entity.CustomerVatNumber = "999888777";
        order.Entity.CustomerInvoiceReference = "PO-42";
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}");
        var json = await response.CheckOk().AsTokenAsync();

        Assert.Equal("Acme AS", json.GetValue<string>("customerName"));
        Assert.Equal("invoice@acme.test", json.GetValue<string>("customerEmail"));
        Assert.Equal("999888777", json.GetValue<string>("customerVatNumber"));
        Assert.Equal("PO-42", json.GetValue<string>("customerInvoiceReference"));
    }

    [Fact]
    public async Task Should_Return_Invoice_Info_When_Order_Is_Invoiced()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, status: Order.OrderStatus.Invoiced);

        var invoice = new Invoice { ExternalInvoiceId = "po-sales-order-1", Orders = [order.Entity] };
        scope.Db.Invoices.Add(invoice);
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?orgId={org.Entity.OrganizationId}");
        var json = await response.CheckOk().AsTokenAsync();

        Assert.Equal(invoice.InvoiceId, json.GetValue<int?>("invoiceId"));
        var invoiceJson = json.GetValue<JsonElement>("invoice");
        Assert.Equal(invoice.InvoiceId, invoiceJson.GetValue<int>("invoiceId"));
        Assert.Equal(invoice.Uuid.ToString(), invoiceJson.GetValue<string>("uuid"));
        Assert.Equal("po-sales-order-1", invoiceJson.GetValue<string>("externalInvoiceId"));
        Assert.False(invoiceJson.GetValue<bool>("paid"));
    }

    [Fact]
    public async Task Should_Not_Return_Invoiced_Order_When_Admin_Of_Other_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, status: Order.OrderStatus.Invoiced);

        scope.Db.Invoices.Add(new Invoice { ExternalInvoiceId = "po-sales-order-2", Orders = [order.Entity] });
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?orgId={otherOrg.Entity.OrganizationId}");
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Return_Registration_Event_When_IncludeRegistration_Is_Set()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/orders/{order.Entity.OrderId}?includeRegistration=true");
        var json = await response.CheckOk().AsTokenAsync();

        var registration = json.GetValue<JsonElement>("registration");
        Assert.Equal(evt.Entity.EventInfoId, registration.GetValue<int>("eventId"));
        Assert.Equal(evt.Entity.Title, registration.GetValue<JsonElement>("event").GetValue<string>("title"));
    }

    [Fact]
    public async Task Should_Require_Auth_To_Create_Order()
    {
        var response = await _factory.CreateClient()
            .PostAsync("/v3/orders");

        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Return_Bad_Request_When_Creating_Order_Without_Registration_Id()
    {
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/orders");

        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Return_Bad_Request_When_Creating_Order_Without_Order_Lines()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/orders", new { registrationId = registration.Entity.RegistrationId });

        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Return_Bad_Request_When_Creating_Order_With_Non_Existing_Registration_Id()
    {
        using var scope = _factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        using var p = await scope.CreateProductAsync(e.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/orders",
                new { registrationId = 1111, lines = new[] { new { productId = p.Entity.ProductId, quantity = 1 } } });

        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Return_Bad_Request_When_Creating_Order_With_Non_Existing_Product_Id()
    {
        using var scope = _factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(e.Entity, user.Entity);

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/orders",
                new
                {
                    registrationId = reg.Entity.RegistrationId,
                    lines = new[] { new { productId = 1111, quantity = 1 } }
                });

        response.CheckBadRequest();
    }

    [Fact]
    public async Task
        Should_Return_Bad_Request_When_Creating_Order_With_Not_Specified_Variant_For_Product_With_Variants()
    {
        using var scope = _factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        using var product = await scope.CreateProductAsync(e.Entity);
        using var variant = await scope.CreateProductVariantAsync(product.Entity);

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/orders",
                new
                {
                    registrationId = reg.Entity.RegistrationId,
                    lines = new[] { new { productId = product.Entity.ProductId, quantity = 1 } }
                });

        await response.CheckBadRequestAsync("variant id should be specified");
    }

    [Fact]
    public async Task
        Should_Return_Bad_Request_When_Updating_Order_With_Not_Specified_Variant_For_Product_With_Variants()
    {
        using var scope = _factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        using var product1 = await scope.CreateProductAsync(e.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, product1.Entity);
        using var product2 = await scope.CreateProductAsync(e.Entity);
        using var variant2 = await scope.CreateProductVariantAsync(product2.Entity);

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/orders/{order.Entity.OrderId}",
                new { lines = new[] { new { productId = product2.Entity.ProductId, quantity = 1 } } });

        await response.CheckBadRequestAsync("variant id should be specified");
    }

    [Fact]
    public async Task Should_Return_Bad_Request_When_Creating_Order_With_Non_Existing_Variant_Id()
    {
        using var scope = _factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(e.Entity);

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/orders",
                new
                {
                    registrationId = reg.Entity.RegistrationId,
                    lines = new[] { new { productId = p.Entity.ProductId, productVariantId = 11334, quantity = 1 } }
                });

        response.CheckBadRequest();
    }

    [Fact]
    public async Task Create_Should_Not_Allow_To_Set_Quantity_Below_Min()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity, minimumQuantity: 2, name: "Test");

        var response = await _factory
            .CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/orders",
                new
                {
                    registrationId = reg.Entity.RegistrationId,
                    lines = new[] { new { productId = p.Entity.ProductId, quantity = 1 } }
                });

        await response.CheckBadRequestAsync("has minimum quantity 2, but current registration has ordered only 1");

        Assert.False(await scope.Db.Orders.AnyAsync());
    }

    [Fact]
    public async Task Should_Allow_Regular_User_To_Create_Order()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(user.Entity)
            .PostAsync("/v3/orders",
                GetOrderCreateData(reg, p, v, p2));

        var token = await response.CheckOk().AsTokenAsync();

        var createdOrder = await CheckOrderCreatedAsync(scope, reg, p, v, p2);
        Assert.Equal(reg.Entity.RegistrationId, createdOrder.RegistrationId);
        Assert.Equal(2, createdOrder.OrderLines.Count);

        var lines = createdOrder.OrderLines
            .ToDictionary(l => l.ProductId);

        Assert.True(lines.ContainsKey(p.Entity.ProductId));
        Assert.Equal(2, lines[p.Entity.ProductId].Quantity);

        Assert.True(lines.ContainsKey(p2.Entity.ProductId));
        Assert.Equal(1, lines[p2.Entity.ProductId].Quantity);

        token.CheckOrder(createdOrder);
    }

    [Fact]
    public async Task Should_Not_Allow_Regular_User_To_Create_Order_For_Someone_Else()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var u1 = await scope.CreateUserAsync();
        using var u2 = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, u2.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(u1.Entity)
            .PostAsync("/v3/orders",
                GetOrderCreateData(reg, p, v, p2));

        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Allow_To_Create_Order_For_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(admin.Entity, Roles.Admin)
            .PostAsync($"/v3/orders?orgId={org.Entity.OrganizationId}",
                GetOrderCreateData(reg, p, v, p2));

        var json = await response.CheckOk().AsTokenAsync();
        json.CheckOrder(await CheckOrderCreatedAsync(scope, reg, p, v, p2));
    }

    [Fact]
    public async Task Should_Not_Allow_Admin_To_Create_Order_From_Other_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(admin.Entity, Roles.Admin)
            .PostAsync($"/v3/orders?orgId={org.Entity.OrganizationId}",
                GetOrderCreateData(reg, p, v, p2));

        response.CheckForbidden();
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task Should_Allow_Power_Admin_To_Create_Any_Order(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);

        var response = await _factory
            .CreateClient()
            .Authenticated(role: role)
            .PostAsync("/v3/orders",
                GetOrderCreateData(reg, p, v, p2));

        response.CheckOk();

        var json = await response.AsTokenAsync();
        json.CheckOrder(await CheckOrderCreatedAsync(scope, reg, p, v, p2));
    }

    [Fact]
    public async Task Should_Require_Auth_To_Update_Order()
    {
        var response = await _factory.CreateClient()
            .PutAsync("/v3/orders/1");

        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Return_Not_Found_When_Updating_Non_Existing_Order()
    {
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync("/v3/orders/10001", new { lines = new[] { new { productId = 1, quantity = 1 } } });

        response.CheckNotFound();
    }

    [Fact]
    public async Task Update_Should_Allow_Admin_To_Set_Quantity_Below_Min()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity, minimumQuantity: 2, name: "Test");
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/orders/{order.Entity.OrderId}",
                new
                {
                    lines = new[]
                    {
                        new
                        {
                            productId = p.Entity.ProductId,
                            productVariantId = v.Entity.ProductVariantId,
                            quantity = 1
                        }
                    }
                });

        response.CheckOk();
    }

    [Fact]
    public async Task Should_Allow_Regular_User_To_Update_Own_Order()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(user.Entity)
            .PutAsync($"/v3/orders/{order.Entity.OrderId}",
                GetOrderUpdateData(p, v, p2));

        response.CheckOk();

        var updatedOrder = await CheckOrderUpdatedAsync(scope, order, p, v, p2);
        var content = await response.AsTokenAsync();
        content.CheckOrder(updatedOrder);
    }

    [Fact]
    public async Task Should_Not_Allow_Regular_User_To_Update_Someone_Elses_Order()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, otherUser.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(user.Entity)
            .PutAsync($"/v3/orders/{order.Entity.OrderId}",
                new
                {
                    lines = new[]
                    {
                        new
                        {
                            productId = p.Entity.ProductId,
                            productVariantId = v.Entity.ProductVariantId,
                            quantity = 1
                        }
                    }
                });

        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Allow_To_Update_Order_For_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(admin.Entity, Roles.Admin)
            .PutAsync($"/v3/orders/{order.Entity.OrderId}?orgId={org.Entity.OrganizationId}",
                GetOrderUpdateData(p, v, p2));

        response.CheckOk();

        var updatedOrder = await CheckOrderUpdatedAsync(scope, order, p, v, p2);
        var json = await response.AsTokenAsync();
        json.CheckOrder(updatedOrder);
    }

    [Fact]
    public async Task Should_Not_Allow_Admin_To_Update_Order_From_Other_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope
            .CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAs(admin.Entity, Roles.Admin)
            .PutAsync($"/v3/orders/{order.Entity.OrderId}?orgId={org.Entity.OrganizationId}",
                GetOrderUpdateData(p, v, p2));

        response.CheckForbidden();
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task Should_Allow_Power_Admin_To_Update_Any_Order(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity);

        var response = await _factory
            .CreateClient()
            .Authenticated(role: role)
            .PutAsync($"/v3/orders/{order.Entity.OrderId}",
                GetOrderUpdateData(p, v, p2));

        response.CheckOk();

        var updatedOrder = await CheckOrderUpdatedAsync(scope, order, p, v, p2);
        var json = await response.AsTokenAsync();
        json.CheckOrder(updatedOrder);
    }

    [Theory]
    [InlineData(Order.OrderStatus.Draft)]
    [InlineData(Order.OrderStatus.Verified)]
    public async Task Should_Allow_To_Update_Order_In_Status(Order.OrderStatus status)
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order =
            await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity, status: status);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/orders/{order.Entity.OrderId}",
                GetOrderUpdateData(p, v, p2));

        response.CheckOk();

        var updatedOrder = await CheckOrderUpdatedAsync(scope, order, p, v, p2);
        var json = await response.AsTokenAsync();
        json.CheckOrder(updatedOrder);
    }

    [Theory]
    [InlineData(Order.OrderStatus.Invoiced)]
    [InlineData(Order.OrderStatus.Refunded)]
    [InlineData(Order.OrderStatus.Cancelled)]
    public async Task Should_Not_Allow_To_Update_Order_In_Status(Order.OrderStatus status)
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var p = await scope.CreateProductAsync(evt.Entity);
        using var p2 = await scope.CreateProductAsync(evt.Entity);
        using var v = await scope.CreateProductVariantAsync(p.Entity);
        using var order =
            await scope.CreateOrderAsync(reg.Entity, p.Entity, v.Entity, status: status);

        var response = await _factory
            .CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/orders/{order.Entity.OrderId}",
                GetOrderUpdateData(p, v, p2));

        await response.CheckBadRequestAsync($"Order {order.Entity.OrderId} cannot be updated being in {status} status");
    }

    private static async Task<Order> CheckOrderCreatedAsync(
        TestServiceScope scope,
        IDisposableEntity<Registration> reg,
        IDisposableEntity<Product> p,
        IDisposableEntity<ProductVariant> v,
        IDisposableEntity<Product> p2)
    {
        var createdOrder = await scope.Db.Orders
            .AsNoTracking()
            .Include(o => o.OrderLines)
            .SingleAsync();

        Assert.Equal(reg.Entity.RegistrationId, createdOrder.RegistrationId);

        CheckOrderAsync(createdOrder, p, v, p2);

        return createdOrder;
    }

    private static async Task<Order> CheckOrderUpdatedAsync(
        TestServiceScope scope,
        IDisposableEntity<Order> order,
        IDisposableEntity<Product> p,
        IDisposableEntity<ProductVariant> v,
        IDisposableEntity<Product> p2)
    {
        var updatedOrder = await scope.Db.Orders
            .AsNoTracking()
            .Include(o => o.OrderLines)
            .FirstOrDefaultAsync(o => o.OrderId == order.Entity.OrderId);

        CheckOrderAsync(updatedOrder, p, v, p2);

        return updatedOrder;
    }

    private static void CheckOrderAsync(
        Order order,
        IDisposableEntity<Product> p,
        IDisposableEntity<ProductVariant> v,
        IDisposableEntity<Product> p2)
    {
        Assert.Equal(2, order.OrderLines.Count);

        var firstLine = order.OrderLines.First();
        Assert.Equal(p.Entity.ProductId, firstLine.ProductId);
        Assert.Equal(v.Entity.ProductVariantId, firstLine.ProductVariantId);
        Assert.Equal(2, firstLine.Quantity);

        var secondLine = order.OrderLines.Last();
        Assert.Equal(p2.Entity.ProductId, secondLine.ProductId);
        Assert.Null(secondLine.ProductVariantId);
        Assert.Equal(1, secondLine.Quantity);
    }

    private static object GetOrderCreateData(
        IDisposableEntity<Registration> reg,
        IDisposableEntity<Product> p,
        IDisposableEntity<ProductVariant> v,
        IDisposableEntity<Product> p2) =>
        new { registrationId = reg.Entity.RegistrationId, lines = GetOrderLinesData(p, v, p2) };

    private static object GetOrderUpdateData(
        IDisposableEntity<Product> p,
        IDisposableEntity<ProductVariant> v,
        IDisposableEntity<Product> p2) =>
        new { lines = GetOrderLinesData(p, v, p2) };

    private static object GetOrderLinesData(
        IDisposableEntity<Product> p,
        IDisposableEntity<ProductVariant> v,
        IDisposableEntity<Product> p2) =>
        new[]
        {
            new
            {
                productId = p.Entity.ProductId,
                productVariantId = v.Entity.ProductVariantId as int?,
                quantity = 2
            },
            new { productId = p2.Entity.ProductId, productVariantId = (int?)null, quantity = 1 }
        };

    #region PATCH Tests

    [Fact]
    public async Task Patch_Should_Require_Auth()
    {
        var client = _factory.CreateClient();
        var response = await client.PatchAsync("/v3/orders/1", new { status = "verified" });
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Patch_Should_Return_NotFound_If_Order_Not_Exists()
    {
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync("/v3/orders/10001", new { status = "verified" });
        response.CheckNotFound();
    }

    [Fact]
    public async Task Patch_Should_Allow_Status_Update_From_Draft_To_Verified()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, status: Order.OrderStatus.Draft);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}", new { status = "verified" });
        response.CheckOk();

        var updatedOrder = await scope.Db.Orders
            .AsNoTracking()
            .SingleAsync(o => o.OrderId == order.Entity.OrderId);

        Assert.Equal(Order.OrderStatus.Verified, updatedOrder.Status);
    }

    [Fact]
    public async Task Patch_Should_Allow_Idempotent_Status_Update()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, status: Order.OrderStatus.Verified);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();

        // Setting the same status should succeed (idempotent operation)
        var response = await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}", new { status = "verified" });
        response.CheckOk();

        var updatedOrder = await scope.Db.Orders
            .AsNoTracking()
            .SingleAsync(o => o.OrderId == order.Entity.OrderId);

        Assert.Equal(Order.OrderStatus.Verified, updatedOrder.Status);
    }

    [Fact]
    public async Task Patch_Should_Reject_Invalid_Status_Transition()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, status: Order.OrderStatus.Verified);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();

        // Cannot go from Verified to Draft
        var response = await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}", new { status = "draft" });
        await response.CheckBadRequestAsync("Orders cannot be set as draft");
    }

    [Fact]
    public async Task Patch_Should_Allow_Comments_Update()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}",
            new { comments = "Updated comment" });
        response.CheckOk();

        var updatedOrder = await scope.Db.Orders
            .AsNoTracking()
            .SingleAsync(o => o.OrderId == order.Entity.OrderId);

        Assert.Equal("Updated comment", updatedOrder.Comments);
    }

    [Fact]
    public async Task Patch_Should_Allow_PaymentMethod_Update()
    {
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}",
            new { paymentMethod = "EmailInvoice" });
        response.CheckOk();

        var updatedOrder = await scope.Db.Orders
            .AsNoTracking()
            .SingleAsync(o => o.OrderId == order.Entity.OrderId);

        Assert.Equal(PaymentMethod.PaymentProvider.EmailInvoice, updatedOrder.PaymentMethod);
    }

    #endregion
}
