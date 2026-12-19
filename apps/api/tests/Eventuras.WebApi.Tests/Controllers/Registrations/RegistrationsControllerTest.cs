using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.TestAbstractions;
using Eventuras.WebApi.Controllers.v3.Registrations;
using Eventuras.WebApi.Models;
using Losol.Communication.Email;
using Microsoft.EntityFrameworkCore;
using Moq;
using NodaTime;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Registrations;

public class RegistrationsControllerTest(CustomWebApiApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    [Fact]
    public async Task Should_Return_Unauthorized_For_Not_Logged_In_User()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/v3/registrations");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Return_Empty_Registration_List()
    {
        var client = factory.CreateClient().Authenticated();

        var response = await client.GetAsync("/v3/registrations");
        var paging = await response.AsTokenAsync();
        paging.CheckEmptyPaging();
    }

    [Theory]
    [InlineData("test", null)]
    [InlineData(-1, null)]
    [InlineData(0, null)]
    [InlineData(null, "test")]
    [InlineData(null, -1)]
    [InlineData(null, 1500)]
    public async Task Should_Return_BadRequest_For_Invalid_Paging_Params(object page, object count)
    {
        var client = factory.CreateClient().Authenticated();

        var q = new List<object>();
        if (page != null)
        {
            q.Add($"page={WebUtility.UrlEncode(page.ToString())}");
        }

        if (count != null)
        {
            q.Add($"count={WebUtility.UrlEncode(count.ToString())}");
        }

        var response = await client.GetAsync("/v3/registrations?" + string.Join("&", q));
        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Use_Paging_For_Registration_List()
    {
        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        using var scope = factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var r1 = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));
        using var r2 = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(2)));
        using var r3 = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(1)));

        var response = await client.GetAsync($"/v3/registrations?page=1&count=2&eventId={e.Entity.EventInfoId}");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 2, 3, (token, r) => token.CheckRegistration(r), r1.Entity, r2.Entity);

        response = await client.GetAsync($"/v3/registrations?page=2&count=2&eventId={e.Entity.EventInfoId}");
        paging = await response.AsTokenAsync();
        paging.CheckPaging(2, 2, 3, (token, r) => token.CheckRegistration(r), r3.Entity);
    }

    [Fact]
    public async Task Should_Limit_Registrations_For_Regular_User()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();

        using var e = await scope.CreateEventAsync();
        using var r1 = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));
        using var r2 = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(2)));
        using var r3 = await scope.CreateRegistrationAsync(e.Entity, otherUser.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(1)));

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);

        var response = await client.GetAsync("/v3/registrations");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 2, (token, r) => token.CheckRegistration(r), r1.Entity, r2.Entity);

        client.AuthenticatedAs(otherUser.Entity);

        response = await client.GetAsync("/v3/registrations");
        paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 1, (token, r) => token.CheckRegistration(r), r3.Entity);
    }

    [Fact]
    public async Task Should_Limit_Registrations_For_Admin()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync();
        using var otherAdmin = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();

        await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        await scope.CreateOrganizationMemberAsync(otherAdmin.Entity, otherOrg.Entity, role: Roles.Admin);

        using var e1 =
            await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var e2 = await scope.CreateEventAsync(organization: otherOrg.Entity,
            organizationId: otherOrg.Entity.OrganizationId);
        using var r1 = await scope.CreateRegistrationAsync(e1.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));
        using var r2 = await scope.CreateRegistrationAsync(e1.Entity, otherUser.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(2)));
        using var r3 = await scope.CreateRegistrationAsync(e2.Entity, otherUser.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(1)));

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);

        var response = await client.GetAsync($"/v3/registrations?orgId={org.Entity.OrganizationId}");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 2, (token, r) => token.CheckRegistration(r), r1.Entity, r2.Entity);

        client.AuthenticatedAs(otherAdmin.Entity, Roles.Admin);

        response = await client.GetAsync($"/v3/registrations?orgId={org.Entity.OrganizationId}");
        paging = await response.AsTokenAsync();
        paging.CheckEmptyPaging();
    }

    [Fact]
    public async Task Should_Not_Limit_Registrations_For_System_Admin()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();

        using var e = await scope.CreateEventAsync();
        using var r1 = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));
        using var r2 = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(2)));
        using var r3 = await scope.CreateRegistrationAsync(e.Entity, otherUser.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(1)));

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        var response = await client.GetAsync($"/v3/registrations?&eventId={e.Entity.EventInfoId}");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 3, (token, r) => token.CheckRegistration(r), r1.Entity, r2.Entity, r3.Entity);
    }

    [Fact]
    public async Task Should_Use_Statuses_Param()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();

        using var e = await scope.CreateEventAsync();
        using var verified = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));
        using var attended = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            status: Registration.RegistrationStatus.Attended,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(2)));
        using var cancelled = await scope.CreateRegistrationAsync(e.Entity, user.Entity,
            status: Registration.RegistrationStatus.Cancelled,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(1)));

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        var response = await client.GetAsync(
            $"/v3/registrations?eventId={e.Entity.EventInfoId}&statuses=Verified&statuses=Attended");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 2, (token, r) => token.CheckRegistration(r),
            verified.Entity, attended.Entity);

        // Without the filter every status is returned.
        response = await client.GetAsync($"/v3/registrations?eventId={e.Entity.EventInfoId}");
        paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 3, (token, r) => token.CheckRegistration(r),
            verified.Entity, attended.Entity, cancelled.Entity);
    }

    [Fact]
    public async Task Should_Sort_Oldest_First_When_Not_Descending_With_Missing_Time_Last()
    {
        using var scope = factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        var now = SystemClock.Instance.Now();
        using var r1 = await scope.CreateRegistrationAsync(e.Entity, user.Entity, time: now.Minus(Duration.FromDays(1)));
        using var r2 = await scope.CreateRegistrationAsync(e.Entity, user.Entity, time: now.Minus(Duration.FromDays(3)));
        using var r3 = await scope.CreateRegistrationAsync(e.Entity, user.Entity, time: now.Minus(Duration.FromDays(2)));
        using var noTime = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        noTime.Entity.RegistrationTime = null;
        await scope.Db.SaveChangesAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        var response = await client.GetAsync($"/v3/registrations?eventId={e.Entity.EventInfoId}");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 4, (token, r) => token.CheckRegistration(r),
            r1.Entity, r3.Entity, r2.Entity, noTime.Entity);

        response = await client.GetAsync($"/v3/registrations?eventId={e.Entity.EventInfoId}&descending=false");
        paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 4, (token, r) => token.CheckRegistration(r),
            r2.Entity, r3.Entity, r1.Entity, noTime.Entity);
    }

    [Fact]
    public async Task Should_Search_Registrations()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync(givenName: $"Kari{tag}", familyName: "Nordmann",
            email: $"kari.{tag}@example.com");
        using var other = await scope.CreateUserAsync(givenName: "Ola", familyName: $"Hansen{tag}",
            email: $"ola.{tag}@example.com");
        using var e1 = await scope.CreateEventAsync(title: $"Fagdag {tag}");
        using var e2 = await scope.CreateEventAsync(title: "Sommerkurs");
        var now = SystemClock.Instance.Now();
        using var r1 = await scope.CreateRegistrationAsync(e1.Entity, user.Entity, time: now.Minus(Duration.FromDays(2)));
        using var r2 = await scope.CreateRegistrationAsync(e2.Entity, other.Entity, time: now.Minus(Duration.FromDays(1)));
        r2.Entity.ParticipantName = $"Deltaker {tag}";
        await scope.Db.SaveChangesAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        async Task Check(string search, params Registration[] expected)
        {
            var response = await client.GetAsync($"/v3/registrations?search={Uri.EscapeDataString(search)}");
            var paging = await response.AsTokenAsync();
            paging.CheckPaging(1, expected.Length, (token, r) => token.CheckRegistration(r), expected);
        }

        await Check($"KARI{tag} nordmann", r1.Entity);
        await Check($"kari.{tag}@EXAMPLE", r1.Entity);
        await Check($"  fagdag {tag} ", r1.Entity);
        await Check($"deltaker {tag}", r2.Entity);
        await Check($"hansen{tag}", r2.Entity);
        await Check(tag, r2.Entity, r1.Entity);

        // Digits can also match other rows' emails, so scope the id lookup to the event.
        var byId = await client.GetAsync(
            $"/v3/registrations?eventId={e1.Entity.EventInfoId}&search={r1.Entity.RegistrationId}");
        (await byId.AsTokenAsync()).CheckPaging(1, 1, (token, r) => token.CheckRegistration(r), r1.Entity);

        await Check($"%{tag}");
        await Check($"_{tag}");
    }

    [Fact]
    public async Task Should_Search_Only_Within_Admin_Org()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync(givenName: $"Søkbar{tag}");
        using var admin = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var e1 =
            await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var e2 = await scope.CreateEventAsync(organization: otherOrg.Entity,
            organizationId: otherOrg.Entity.OrganizationId);
        using var r1 = await scope.CreateRegistrationAsync(e1.Entity, user.Entity);
        using var r2 = await scope.CreateRegistrationAsync(e2.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);

        var response = await client.GetAsync($"/v3/registrations?orgId={org.Entity.OrganizationId}&search=søkbar{tag}");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging(1, 1, (token, r) => token.CheckRegistration(r), r1.Entity);

        response = await client.GetAsync(
            $"/v3/registrations?orgId={org.Entity.OrganizationId}&search={r2.Entity.RegistrationId}");
        var content = await response.CheckOkAndGetContentAsync<PageResponseDto<RegistrationDto>>();
        Assert.DoesNotContain(content.Data, r => r.RegistrationId == r2.Entity.RegistrationId);
    }

    [Fact]
    public async Task Should_Reject_Too_Long_Search()
    {
        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/registrations?search={new string('a', 101)}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Should_Not_Include_User_And_Event_Info_By_Default()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();

        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        var response = await client.GetAsync($"/v3/registrations?&eventId={evt.Entity.EventInfoId}");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging((token, r) =>
            {
                token.CheckRegistration(r);
                Assert.Equal(JsonValueKind.Null, token.GetValue<JsonElement>("user").ValueKind);
                Assert.Equal(JsonValueKind.Null, token.GetValue<JsonElement>("event").ValueKind);
            },
            reg.Entity);
    }

    [Fact]
    public async Task Should_Use_IncludeUserInfo_Param()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();

        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        var response =
            await client.GetAsync($"/v3/registrations?includeUserInfo=true&eventId={evt.Entity.EventInfoId}");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging((token, r) =>
            {
                token.CheckRegistration(r, true);
                Assert.NotEqual(JsonValueKind.Null, token.GetValue<JsonElement>("user").ValueKind);
                Assert.Equal(JsonValueKind.Null, token.GetValue<JsonElement>("event").ValueKind);
            },
            reg.Entity);
    }

    [Fact]
    public async Task Should_Use_IncludeEventInfo_Param()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var otherUser = await scope.CreateUserAsync();

        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity,
            time: SystemClock.Instance.Now().Plus(Duration.FromDays(3)));

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();

        var response =
            await client.GetAsync($"/v3/registrations?eventId={evt.Entity.EventInfoId}&includeEventInfo=true");
        var paging = await response.AsTokenAsync();
        paging.CheckPaging((token, r) =>
            {
                token.CheckRegistration(r, false, true);
                Assert.NotEqual(JsonValueKind.Null, token.GetValue<JsonElement>("event").ValueKind);
                Assert.Equal(JsonValueKind.Null, token.GetValue<JsonElement>("user").ValueKind);
            },
            reg.Entity);
    }

    [Fact]
    public async Task Should_Require_Auth_For_Creating_New_Reg()
    {
        var client = factory.CreateClient();
        var response = await client.PostAsync("/v3/registrations",
            new { userId = Guid.NewGuid(), eventId = Guid.NewGuid() });
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Return_Not_Found_For_Unknown_User_Id()
    {
        // Use a SystemAdmin client so access control doesn't refuse the call
        // before the unknown-user lookup runs — we want to assert what
        // happens when the user ID itself is bogus.
        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        using var scope = factory.Services.NewTestScope();
        using var e = await scope.CreateEventAsync();
        var response = await client.PostAsync("/v3/registrations",
            new { userId = Guid.NewGuid(), eventId = e.Entity.EventInfoId });
        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Return_Not_Found_For_Unknown_Event_Id()
    {
        var client = factory.CreateClient().Authenticated();
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        var response = await client.PostAsync("/v3/registrations", new { userId = user.Entity.Id, eventId = 1001 });
        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Require_Event_Id_For_Creating_New_Reg()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations", new { userId = user.Entity.Id });
        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Require_User_Id_For_Creating_New_Reg()
    {
        var client = factory.CreateClient().Authenticated();
        var response = await client.PostAsync("/v3/registrations", new { eventId = 10001 });
        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Not_Allow_Admin_To_Create_Reg_For_Inaccessible_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var e = await scope.CreateEventAsync(organization: org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.PostAsync($"/v3/registrations?orgId={org.Entity.OrganizationId}",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId });
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Allow_Regular_User_To_Register_To_Event_Open_For_Registrations()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId });
        response.CheckOk();

        var reg = await scope.Db.Registrations.SingleAsync(r =>
            r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
    }

    [Theory]
    [InlineData(Registration.RegistrationStatus.Verified)]
    [InlineData(Registration.RegistrationStatus.Cancelled)]
    public async Task Should_Return_Conflict_When_User_Is_Already_Registered(Registration.RegistrationStatus status)
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);
        using var existing = await scope.CreateRegistrationAsync(e.Entity, user.Entity, status);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId });
        response.CheckConflict();

        Assert.Equal(1, await scope.Db.Registrations.CountAsync(r =>
            r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id));
    }

    [Fact]
    public async Task Should_Allow_Regular_User_To_Register_Via_Alias_Endpoint()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync($"/v3/registrations/me/{e.Entity.EventInfoId}");
        response.CheckOk();

        var reg = await scope.Db.Registrations.SingleAsync(r =>
            r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
    }

    [Fact]
    public async Task Should_Not_Create_Order_When_Using_Alias_Endpoint_With_No_Params()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);
        using var mandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 1);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync($"/v3/registrations/me/{e.Entity.EventInfoId}");
        response.CheckOk();

        var reg = await scope.Db.Registrations.Include(r => r.Orders)
            .SingleAsync(r => r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
        Assert.Empty(reg.Orders);
    }

    [Fact]
    public async Task Self_Registration_Alias_Endpoint_Should_Support_CreateOrder_Param()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);
        using var mandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 2);
        using var nonMandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 0);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync($"/v3/registrations/me/{e.Entity.EventInfoId}?createOrder=true");
        response.CheckOk();

        var reg = await scope.Db.Registrations.Include(r => r.Orders)
            .ThenInclude(o => o.OrderLines)
            .SingleAsync(r => r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
        Assert.Single(reg.Orders);

        var order = reg.Orders.Single();
        Assert.Single(order.OrderLines);

        var line = order.OrderLines.Single();
        Assert.Equal(mandatoryProduct.Entity.ProductId, line.ProductId);
        Assert.Equal(mandatoryProduct.Entity.MinimumQuantity, line.Quantity);
    }

    [Fact]
    public async Task Should_Not_Allow_Regular_User_To_Register_To_Event_Not_Open_For_Registrations()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.Planned);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId });
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Not_Create_Order_By_Default()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);
        using var mandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 1);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId });
        response.CheckOk();

        var reg = await scope.Db.Registrations.Include(r => r.Orders)
            .SingleAsync(r => r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
        Assert.Empty(reg.Orders);
    }

    [Fact]
    public async Task Should_Close_Event_When_Filling_Last_Spot()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt =
            await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen, maxParticipants: 1);
        using var mandatoryProduct = await scope.CreateProductAsync(evt.Entity, minimumQuantity: 1);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = evt.Entity.EventInfoId, createOrder = true });
        response.CheckOk();

        var reg = await scope.Db.Registrations.Include(r => r.Orders)
            .SingleAsync(r => r.EventInfoId == evt.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
        Assert.NotEmpty(reg.Orders);
        Assert.Equal(Registration.RegistrationStatus.Verified, reg.Status);

        var updatedEvent = await scope.Db.EventInfos.AsNoTracking()
            .SingleAsync(e => e.EventInfoId == evt.Entity.EventInfoId);
        Assert.Equal(EventInfo.EventInfoStatus.RegistrationsClosed, updatedEvent.Status);
    }

    [Fact]
    public async Task Should_Refuse_Self_Service_Registration_When_Event_At_Capacity()
    {
        // Event at capacity, status still RegistrationsOpen (no one has flipped
        // it yet): the in-service capacity gate must refuse with 400 to prevent
        // a race where two requests slip past the status flip.
        using var scope = factory.Services.NewTestScope();
        using var existing = await scope.CreateUserAsync();
        using var newcomer = await scope.CreateUserAsync();
        using var evt =
            await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen, maxParticipants: 1);
        using var _ = await scope.CreateRegistrationAsync(evt.Entity, existing.Entity,
            status: Registration.RegistrationStatus.Verified);

        var client = factory.CreateClient().AuthenticatedAs(newcomer.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = newcomer.Entity.Id, eventId = evt.Entity.EventInfoId });

        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Forbid_Self_Service_Registration_When_Event_Registrations_Closed()
    {
        // Once the event has flipped to RegistrationsClosed (typically after a
        // previous registration filled the last spot), self-service callers
        // should be refused by the access-control layer with 403 — not by the
        // capacity gate with 400. Admins are unaffected.
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt =
            await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsClosed);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = evt.Entity.EventInfoId });

        response.CheckForbidden();
    }

    [Fact]
    public async Task Admin_Can_Overbook_Event_That_Is_Closed_And_Status_Stays_Closed()
    {
        // Admin overbooks an already-Closed event (EnforceCapacity=false in the
        // controller). The status must remain Closed afterwards so self-service
        // attempts continue to hit the 403 path.
        using var scope = factory.Services.NewTestScope();
        using var existing = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.SystemAdmin);
        using var target = await scope.CreateUserAsync();
        using var evt =
            await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsClosed, maxParticipants: 1);
        using var _ = await scope.CreateRegistrationAsync(evt.Entity, existing.Entity,
            status: Registration.RegistrationStatus.Verified);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.SystemAdmin);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = target.Entity.Id, eventId = evt.Entity.EventInfoId });
        response.CheckOk();

        var updatedEvent = await scope.Db.EventInfos.AsNoTracking()
            .SingleAsync(e => e.EventInfoId == evt.Entity.EventInfoId);
        Assert.Equal(EventInfo.EventInfoStatus.RegistrationsClosed, updatedEvent.Status);
    }

    [Fact]
    public async Task Should_Handle_Waiting_List_Status()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.WaitingList);
        using var mandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 1);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId, createOrder = true });
        response.CheckOk();

        var reg = await scope.Db.Registrations.Include(r => r.Orders)
            .SingleAsync(r => r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
        Assert.Empty(reg.Orders);
        Assert.Equal(Registration.RegistrationStatus.WaitingList, reg.Status);
    }

    [Fact]
    public async Task Should_Order_Selected_Products_Before_Sending_The_Receipt()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);
        var mandatoryName = $"Mandatory {Guid.NewGuid()}";
        var optionalName = $"Optional {Guid.NewGuid()}";
        using var mandatoryProduct = await scope.CreateProductAsync(e.Entity, mandatoryName, minimumQuantity: 1);
        using var optionalProduct = await scope.CreateProductAsync(e.Entity, optionalName, minimumQuantity: 0);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations", new
        {
            userId = user.Entity.Id,
            eventId = e.Entity.EventInfoId,
            createOrder = true,
            products = new[]
            {
                new { productId = mandatoryProduct.Entity.ProductId, quantity = 1 },
                new { productId = optionalProduct.Entity.ProductId, quantity = 2 }
            }
        });
        response.CheckOk();

        var reg = await scope.Db.Registrations.AsNoTracking()
            .Include(r => r.Orders).ThenInclude(o => o.OrderLines)
            .SingleAsync(r => r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);
        var lines = reg.Orders.SelectMany(o => o.OrderLines).ToList();
        Assert.Contains(lines, l => l.ProductId == mandatoryProduct.Entity.ProductId && l.Quantity == 1);
        Assert.Contains(lines, l => l.ProductId == optionalProduct.Entity.ProductId && l.Quantity == 2);

        // The receipt goes out once, after the order holds everything the participant selected.
        factory.EmailSenderMock.Verify(s => s.SendEmailAsync(
            It.Is<EmailModel>(m => m.HtmlBody.Contains(mandatoryName) && m.HtmlBody.Contains(optionalName)),
            It.IsAny<EmailOptions>()), Times.Once);
    }
    [Fact]
    public async Task Should_Keep_Mandatory_Products_When_Only_Selections_Are_Sent()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);
        using var mandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 1);
        using var optionalProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 0);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations", new
        {
            userId = user.Entity.Id,
            eventId = e.Entity.EventInfoId,
            createOrder = true,
            // Only the optional selection: the mandatory product is the event's rule, not a choice.
            products = new[] { new { productId = optionalProduct.Entity.ProductId, quantity = 1 } }
        });
        response.CheckOk();

        var reg = await scope.Db.Registrations.AsNoTracking()
            .Include(r => r.Orders).ThenInclude(o => o.OrderLines)
            .SingleAsync(r => r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);
        var lines = reg.Orders.SelectMany(o => o.OrderLines).ToList();

        Assert.Contains(lines, l => l.ProductId == mandatoryProduct.Entity.ProductId && l.Quantity == 1);
        Assert.Contains(lines, l => l.ProductId == optionalProduct.Entity.ProductId && l.Quantity == 1);
    }

    [Fact]
    public async Task Should_Use_CreateOrder_Param_When_Creating_New_Reg()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(status: EventInfo.EventInfoStatus.RegistrationsOpen);
        using var mandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 2);
        using var nonMandatoryProduct = await scope.CreateProductAsync(e.Entity, minimumQuantity: 0);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId, createOrder = true });

        // Validate response JSON has order and products:
        var content = await response.CheckOkAndGetContentAsync<RegistrationDto>();

        var reg = await scope.Db.Registrations.Include(r => r.Orders)
            .ThenInclude(o => o.OrderLines)
            .SingleAsync(r => r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);
        ModelValidations.CheckRegistration(reg, content, checkAutoCreatedOrder: true, checkProducts: true);

        // Validate order is saved in database:
        Assert.Single(reg.Orders);
        var order = reg.Orders[0];

        Assert.Single(order.OrderLines);
        var orderLine = order.OrderLines[0];

        Assert.Equal(mandatoryProduct.Entity.ProductId, orderLine.ProductId);
        Assert.Equal(mandatoryProduct.Entity.MinimumQuantity, orderLine.Quantity);
    }

    [Fact]
    public async Task Should_Allow_Admin_To_Create_Reg_For_Accessible_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(email: "admin@test.com", role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var e = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.PostAsync($"/v3/registrations?orgId={org.Entity.OrganizationId}",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId });
        response.CheckOk();

        var reg = await scope.Db.Registrations.SingleAsync(r =>
            r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
    }

    [Theory]
    [MemberData(nameof(GetRegInfoWithAdditionalInfoFilled))]
    public async Task Should_Allow_Admin_To_Provide_Extra_Info_When_Creating_New_Reg(Func<Guid, int, object> f,
        Action<Registration> check)
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var e = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.PostAsync($"/v3/registrations?orgId={org.Entity.OrganizationId}",
            f(user.Entity.Id, e.Entity.EventInfoId));
        response.CheckOk();

        var reg = await scope.Db.Registrations.SingleAsync(r =>
            r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
        check(reg);
    }

    [Fact]
    public async Task Should_Allow_System_Admin_To_Create_Reg_For_Any_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PostAsync("/v3/registrations",
            new { userId = user.Entity.Id, eventId = e.Entity.EventInfoId });
        response.CheckOk();

        var reg = await scope.Db.Registrations.SingleAsync(r =>
            r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
    }

    [Theory]
    [MemberData(nameof(GetRegInfoWithAdditionalInfoFilled))]
    public async Task Should_Allow_System_Admin_To_Provide_Extra_Info(Func<Guid, int, object> f,
        Action<Registration> check)
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PostAsync("/v3/registrations", f(user.Entity.Id, e.Entity.EventInfoId));
        response.CheckOk();

        var reg = await scope.Db.Registrations.SingleAsync(r =>
            r.EventInfoId == e.Entity.EventInfoId && r.UserId == user.Entity.Id);

        var token = await response.AsTokenAsync();
        token.CheckRegistration(reg);
        check(reg);
    }

    [Fact]
    public async Task Should_Require_Auth_For_Updating_Reg()
    {
        var client = factory.CreateClient();
        var response = await client.PutAsync("/v3/registrations/1", new { type = 1 });
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Return_Not_Found_When_Updating_Unknown_Reg()
    {
        var randomId = Random.Shared.Next(1000000, int.MaxValue);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PutAsync($"/v3/registrations/{randomId}", new { type = 1 });
        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Not_Allow_Regular_User_To_Update_Own_Reg()
    {
        var client = factory.CreateClient().Authenticated();
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync();
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        var response = await client.PutAsync($"/v3/registrations/{registration.Entity.RegistrationId}", new { });
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Not_Allow_Admin_To_Update_Reg_For_Inaccessible_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var e = await scope.CreateEventAsync(organization: org.Entity);
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.PutAsync(
            $"/v3/registrations/{registration.Entity.RegistrationId}?orgId={org.Entity.OrganizationId}",
            new { type = 2 });
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Allow_SystemAdmin_To_Update_Reg_For_Accessible_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.SystemAdmin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var e = await scope.CreateEventAsync(organization: org.Entity);
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        Assert.Equal(Registration.RegistrationType.Participant, registration.Entity.Type);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.SystemAdmin);
        var response = await client.PutAsync(
            $"/v3/registrations/{registration.Entity.RegistrationId}?orgId={org.Entity.OrganizationId}",
            new { type = 2 });
        response.CheckOk();

        var updated = await LoadAndCheckAsync(scope, registration.Entity,
            updated => Assert.Equal(Registration.RegistrationType.Staff, updated.Type));

        var token = await response.AsTokenAsync();
        token.CheckRegistration(updated);
    }

    [Fact(Skip = "Rewrite when organization admin is in place again.")]
    public async Task Should_Allow_Admin_To_Update_Reg_For_Accessible_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var e = await scope.CreateEventAsync(organization: org.Entity);
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        Assert.Equal(Registration.RegistrationType.Participant, registration.Entity.Type);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.PutAsync(
            $"/v3/registrations/{registration.Entity.RegistrationId}?orgId={org.Entity.OrganizationId}",
            new { type = 2 });
        response.CheckOk();

        var updated = await LoadAndCheckAsync(scope, registration.Entity,
            updated => Assert.Equal(Registration.RegistrationType.Staff, updated.Type));

        var token = await response.AsTokenAsync();
        token.CheckRegistration(updated);
    }

    [Fact]
    public async Task Should_Allow_System_Admin_To_Update_Any_Reg()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync();
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response =
            await client.PutAsync($"/v3/registrations/{registration.Entity.RegistrationId}", new { type = 2 });
        response.CheckOk();

        var updated = await LoadAndCheckAsync(scope, registration.Entity,
            updated => Assert.Equal(Registration.RegistrationType.Staff, updated.Type));

        var token = await response.AsTokenAsync();
        token.CheckRegistration(updated);
    }

    [Fact]
    public async Task Should_Require_Auth_For_Cancelling_Reg()
    {
        var client = factory.CreateClient();
        var response = await client.DeleteAsync("/v3/registrations/1");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Return_Not_Found_When_Cancelling_Unknown_Reg()
    {
        var randomId = Random.Shared.Next(1000000, int.MaxValue);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.DeleteAsync($"/v3/registrations/{randomId}");
        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Not_Allow_Regular_User_To_Cancel_Own_Reg()
    {
        var client = factory.CreateClient().Authenticated();
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync();
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        var response = await client.DeleteAsync($"/v3/registrations/{registration.Entity.RegistrationId}");
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Not_Allow_Admin_To_Cancel_Reg_For_Inaccessible_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var e = await scope.CreateEventAsync(organization: org.Entity);
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.DeleteAsync(
                $"/v3/registrations/{registration.Entity.RegistrationId}?orgId={org.Entity.OrganizationId}");
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Allow_Admin_To_Cancel_Reg_For_Accessible_Event()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var e = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);
        Assert.Equal(Registration.RegistrationType.Participant, registration.Entity.Type);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response =
            await client.DeleteAsync(
                $"/v3/registrations/{registration.Entity.RegistrationId}?orgId={org.Entity.OrganizationId}");
        response.CheckOk();

        await LoadAndCheckAsync(scope, registration.Entity,
            updated => Assert.Equal(Registration.RegistrationStatus.Cancelled, updated.Status));
    }

    [Fact]
    public async Task Should_Allow_System_Admin_To_Cancel_Any_Reg()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync();
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.DeleteAsync($"/v3/registrations/{registration.Entity.RegistrationId}");
        response.CheckOk();

        await LoadAndCheckAsync(scope, registration.Entity,
            updated => Assert.Equal(Registration.RegistrationStatus.Cancelled, updated.Status));
    }

    [Fact]
    public async Task Should_Allow_To_Update_Registration_Within_24h_Even_After_Last_Cancellation_Date()
    {
        var now = SystemClock.Instance.GetCurrentInstant();
        var today = now.InZone(DateTimeZoneProviders.Tzdb.GetSystemDefault()).Date;

        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync(lastRegistrationDate: today.PlusDays(3),
            lastCancellationDate: today.PlusDays(2));
        using var registration = await scope.CreateRegistrationAsync(e.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response =
            await client.PutAsync($"/v3/registrations/{registration.Entity.RegistrationId}", new { type = 2 });
        response.CheckOk();

        await LoadAndCheckAsync(scope, registration.Entity,
            updated => Assert.Equal(Registration.RegistrationType.Staff, updated.Type));
    }

    [Fact]
    public async Task Should_Allow_To_Cancel_Second_Time()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var e = await scope.CreateEventAsync();
        using var registration =
            await scope.CreateRegistrationAsync(e.Entity, user.Entity, Registration.RegistrationStatus.Cancelled);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.DeleteAsync($"/v3/registrations/{registration.Entity.RegistrationId}");
        response.CheckOk();

        await LoadAndCheckAsync(scope, registration.Entity,
            updated => Assert.Equal(Registration.RegistrationStatus.Cancelled, updated.Status));
    }

    private async Task<Registration> LoadAndCheckAsync(TestServiceScope scope, Registration registration,
        Action<Registration> check)
    {
        var updated = await scope.Db.Registrations.AsNoTracking()
            .SingleAsync(r => r.RegistrationId == registration.RegistrationId);

        check(updated);
        return updated;
    }

    #region PATCH Tests

    [Fact]
    public async Task Patch_Should_Require_Auth()
    {
        var client = factory.CreateClient();
        var response = await client.PatchAsync("/v3/registrations/1", new { status = "Verified" });
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Patch_Should_Return_NotFound_For_Missing_Registration()
    {
        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync("/v3/registrations/10001", new { status = "Verified" });
        response.CheckNotFound();
    }

    [Fact]
    public async Task Patch_Should_Update_Status_And_Type()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { status = "Verified", type = "Student" });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity, updated =>
        {
            Assert.Equal(Registration.RegistrationStatus.Verified, updated.Status);
            Assert.Equal(Registration.RegistrationType.Student, updated.Type);
        });
    }

    [Fact]
    public async Task Patch_Should_Update_PaymentMethod()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { paymentMethod = "StripeDirect" });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity,
            updated => Assert.Equal(PaymentMethod.PaymentProvider.StripeDirect, updated.PaymentMethod));
    }

    [Fact]
    public async Task Patch_Should_Update_CertificateComment()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { certificateComment = "Well done" });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity,
            updated => Assert.Equal("Well done", updated.CertificateComment));
    }

    [Fact]
    public async Task Patch_Should_Update_Customer_Vat_And_Invoice_Reference()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { customerVatNumber = "NO999888777", customerInvoiceReference = "PO-42" });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity, updated =>
        {
            Assert.Equal("NO999888777", updated.CustomerVatNumber);
            Assert.Equal("PO-42", updated.CustomerInvoiceReference);
        });
    }

    [Fact]
    public async Task Patch_Should_Null_Notes_When_Explicit_Null()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        // Seed notes so we can observe clearing them.
        reg.Entity.Notes = "to be cleared";
        await scope.Db.SaveChangesAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        // Anonymous object with an explicit null string serializes as `"notes":null`
        // under System.Text.Json's default settings (DefaultIgnoreCondition = Never),
        // which is what we need to trigger the JSON-Merge-Patch clear semantics.
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { notes = (string)null });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity, updated => Assert.Null(updated.Notes));
    }

    [Fact]
    public async Task Patch_Should_Null_CertificateComment_When_Explicit_Null()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        reg.Entity.CertificateComment = "to be cleared";
        await scope.Db.SaveChangesAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { certificateComment = (string)null });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity, updated => Assert.Null(updated.CertificateComment));
    }

    [Fact]
    public async Task Patch_Should_Null_CustomerVatNumber_When_Explicit_Null()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        reg.Entity.CustomerVatNumber = "NO999888777";
        await scope.Db.SaveChangesAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { customerVatNumber = (string)null });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity, updated => Assert.Null(updated.CustomerVatNumber));
    }

    [Fact]
    public async Task Patch_Should_Null_CustomerInvoiceReference_When_Explicit_Null()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        reg.Entity.CustomerInvoiceReference = "PO-42";
        await scope.Db.SaveChangesAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { customerInvoiceReference = (string)null });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity,
            updated => Assert.Null(updated.CustomerInvoiceReference));
    }

    [Fact]
    public async Task Patch_Should_Reject_Explicit_Null_For_NonNullable_Status()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        // Non-nullable enum: explicit null must not silently succeed.
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { status = (string)null });

        response.CheckBadRequest();
    }

    [Fact]
    public async Task Patch_Should_Not_Touch_Notes_When_Field_Absent()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        reg.Entity.Notes = "keep me";
        await scope.Db.SaveChangesAsync();

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        // Body only sets status — notes must stay as "keep me".
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { status = "Verified" });
        response.CheckOk();

        await LoadAndCheckAsync(scope, reg.Entity, updated =>
        {
            Assert.Equal("keep me", updated.Notes);
            Assert.Equal(Registration.RegistrationStatus.Verified, updated.Status);
        });
    }

    [Fact]
    public async Task Patch_Response_Should_Include_New_Fields()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new
            {
                certificateComment = "ok",
                customerVatNumber = "NO123",
                customerInvoiceReference = "REF-1",
                paymentMethod = "StripeDirect",
            });
        var dto = await response.AsTokenAsync();

        Assert.Equal(reg.Entity.Uuid.ToString(), dto.GetProperty("uuid").GetString());
        Assert.Equal("ok", dto.GetProperty("certificateComment").GetString());
        Assert.Equal("NO123", dto.GetProperty("customerVatNumber").GetString());
        Assert.Equal("REF-1", dto.GetProperty("customerInvoiceReference").GetString());
        Assert.Equal("StripeDirect", dto.GetProperty("paymentMethod").GetString());
        Assert.NotEqual(JsonValueKind.Null, dto.GetProperty("registrationTime").ValueKind);
    }

    #endregion

    public static object[][] GetRegInfoWithAdditionalInfoFilled()
        => new[]
        {
            new object[]
            {
                new Func<Guid, int, object>((userId, eventId) => new { userId, eventId, notes = "test" }),
                new Action<Registration>(reg => Assert.Equal("test", reg.Notes))
            },
            new object[]
            {
                new Func<Guid, int, object>((userId, eventId) => new { userId, eventId, type = 1 }),
                new Action<Registration>(reg => Assert.Equal(Registration.RegistrationType.Student, reg.Type))
            },
            new object[]
            {
                new Func<Guid, int, object>((userId, eventId) =>
                    new { userId, eventId, customer = new { name = "test" } }),
                new Action<Registration>(reg => Assert.Equal("test", reg.CustomerName))
            }
        };
}
