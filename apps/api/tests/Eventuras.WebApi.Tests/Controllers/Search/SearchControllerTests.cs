using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.Services.Search;
using Eventuras.TestAbstractions;
using Eventuras.WebApi.Controllers.v3.Search;
using NodaTime;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Search;

public class SearchControllerTests : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private readonly CustomWebApiApplicationFactory<Program> _factory;

    public SearchControllerTests(CustomWebApiApplicationFactory<Program> factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    private static string NewToken() => "zq" + Guid.NewGuid().ToString("N")[..10];

    private static async Task<SearchResultDto> SearchAsync(HttpClient client, string query, int? orgId = null,
        string extra = "")
    {
        var url = $"/v3/search?q={Uri.EscapeDataString(query)}{extra}";
        if (orgId.HasValue)
        {
            url += $"&orgId={orgId}";
        }

        var response = await client.GetAsync(url);
        return await response.CheckOkAndGetContentAsync<SearchResultDto>();
    }

    private static SearchResultGroupDto Group(SearchResultDto result, SearchResultType type) =>
        result.Groups.SingleOrDefault(g => g.Type == type);

    [Fact]
    public async Task Should_Return_Only_Public_Events_Without_Admin_Urls_When_Anonymous()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var published = await scope.CreateEventAsync(title: $"Fagdag {token}", slug: "fagdag");
        using var draft = await scope.CreateEventAsync(title: $"Utkast {token}",
            status: EventInfo.EventInfoStatus.Draft);
        using var archived = await scope.CreateEventAsync(title: $"Arkiv {token}", archived: true);
        using var collection = await scope.CreateEventCollectionAsync(name: $"Samling {token}", slug: "samling");
        using var user = await scope.CreateUserAsync(givenName: token);
        using var registration = await scope.CreateRegistrationAsync(published.Entity, user.Entity);

        var result = await SearchAsync(_factory.CreateClient(), token.ToUpperInvariant());

        Assert.Equal(new[] { SearchResultType.Event, SearchResultType.Collection },
            result.Groups.Select(g => g.Type));

        var evt = Assert.Single(Group(result, SearchResultType.Event).Items);
        Assert.Equal(published.Entity.EventInfoId.ToString(), evt.Id);
        Assert.Equal(published.Entity.Uuid, evt.Uuid);
        Assert.Equal($"/events/{published.Entity.EventInfoId}/fagdag", evt.PublicUrl);
        Assert.Null(evt.AdminUrl);

        var col = Assert.Single(Group(result, SearchResultType.Collection).Items);
        Assert.Equal($"/collections/{collection.Entity.CollectionId}/samling", col.PublicUrl);
        Assert.Null(col.AdminUrl);
    }

    [Fact]
    public async Task Should_Order_Upcoming_Events_Before_Past_Events()
    {
        var token = NewToken();
        var today = SystemClock.Instance.Today();
        using var scope = _factory.Services.NewTestScope();
        using var longAgo = await scope.CreateEventAsync(title: $"A {token}", dateStart: today.PlusDays(-60));
        using var later = await scope.CreateEventAsync(title: $"B {token}", dateStart: today.PlusDays(30));
        using var recent = await scope.CreateEventAsync(title: $"C {token}", dateStart: today.PlusDays(-10));
        using var soon = await scope.CreateEventAsync(title: $"D {token}", dateStart: today.PlusDays(2),
            dateEnd: today.PlusDays(3));

        var result = await SearchAsync(_factory.CreateClient(), token);

        var items = Group(result, SearchResultType.Event).Items;
        Assert.Equal(
            new[] { soon.Entity, later.Entity, recent.Entity, longAgo.Entity }
                .Select(e => e.EventInfoId.ToString()),
            items.Select(i => i.Id));
        Assert.StartsWith(today.PlusDays(2).ToString("uuuu-MM-dd", null), items[0].Subtitle);
    }

    [Fact]
    public async Task Should_Return_Own_Registrations_Only_When_Logged_In()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var other = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync(title: $"Kurs {token}");
        using var mine = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var theirs = await scope.CreateRegistrationAsync(evt.Entity, other.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(user.Entity);
        var result = await SearchAsync(client, token);

        Assert.Equal(
            new[] { SearchResultType.Event, SearchResultType.Collection, SearchResultType.MyRegistration },
            result.Groups.Select(g => g.Type));

        var item = Assert.Single(Group(result, SearchResultType.MyRegistration).Items);
        Assert.Equal(mine.Entity.RegistrationId.ToString(), item.Id);
        Assert.Equal(evt.Entity.Title, item.Title);
        Assert.Equal("Verified", item.Subtitle);
        Assert.Equal($"/user/events/{evt.Entity.EventInfoId}", item.PublicUrl);
        Assert.Null(item.AdminUrl);
    }

    [Fact]
    public async Task Should_Not_Give_Admin_Results_When_Admin_Is_Not_Member_Of_Selected_Org()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var draft = await scope.CreateEventAsync(title: $"Utkast {token}", organization: org.Entity,
            status: EventInfo.EventInfoStatus.Draft);
        using var member = await scope.CreateUserAsync(givenName: token, organization: org.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var result = await SearchAsync(client, token, org.Entity.OrganizationId);

        Assert.DoesNotContain(result.Groups, g => g.Type == SearchResultType.User);
        Assert.Empty(Group(result, SearchResultType.Event).Items);
    }

    [Fact]
    public async Task Should_Return_Selected_Org_Data_Only_When_Org_Admin()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin, organization: org.Entity);

        using var draft = await scope.CreateEventAsync(title: $"Utkast {token}", slug: "utkast",
            organization: org.Entity, status: EventInfo.EventInfoStatus.Draft);
        using var open = await scope.CreateEventAsync(title: $"Åpen {token}", slug: "apen",
            organization: org.Entity);
        using var otherEvent = await scope.CreateEventAsync(title: $"Annen {token}", organization: otherOrg.Entity);

        using var member = await scope.CreateUserAsync(givenName: token, familyName: "Medlem",
            email: $"{token}@example.com", organization: org.Entity);
        using var outsider = await scope.CreateUserAsync(givenName: token, organization: otherOrg.Entity);

        using var reg = await scope.CreateRegistrationAsync(open.Entity, member.Entity);
        using var otherReg = await scope.CreateRegistrationAsync(otherEvent.Entity, outsider.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity);
        using var otherOrder = await scope.CreateOrderAsync(otherReg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var result = await SearchAsync(client, token, org.Entity.OrganizationId);

        Assert.Equal(
            new[]
            {
                SearchResultType.Event, SearchResultType.Collection, SearchResultType.MyRegistration,
                SearchResultType.User, SearchResultType.Registration, SearchResultType.Order
            },
            result.Groups.Select(g => g.Type));

        var events = Group(result, SearchResultType.Event).Items;
        Assert.Equal(2, events.Count);
        var draftItem = Assert.Single(events, e => e.Id == draft.Entity.EventInfoId.ToString());
        Assert.Null(draftItem.PublicUrl);
        Assert.Equal($"/admin/events/{draft.Entity.EventInfoId}", draftItem.AdminUrl);
        var openItem = Assert.Single(events, e => e.Id == open.Entity.EventInfoId.ToString());
        Assert.Equal($"/events/{open.Entity.EventInfoId}/apen", openItem.PublicUrl);
        Assert.Equal($"/admin/events/{open.Entity.EventInfoId}", openItem.AdminUrl);

        var user = Assert.Single(Group(result, SearchResultType.User).Items);
        Assert.Equal(member.Entity.Id.ToString(), user.Id);
        Assert.Equal($"{token} Medlem", user.Title);
        Assert.Equal($"{token}@example.com", user.Subtitle);
        Assert.Equal($"/admin/users/{member.Entity.Id}", user.AdminUrl);
        Assert.Null(user.PublicUrl);

        var registration = Assert.Single(Group(result, SearchResultType.Registration).Items);
        Assert.Equal(reg.Entity.RegistrationId.ToString(), registration.Id);
        Assert.Equal($"{token} Medlem · {open.Entity.Title} · Verified", registration.Subtitle);
        Assert.Equal($"/admin/registrations/{reg.Entity.RegistrationId}", registration.AdminUrl);

        var orderItem = Assert.Single(Group(result, SearchResultType.Order).Items);
        Assert.Equal(order.Entity.OrderId.ToString(), orderItem.Id);
        Assert.Equal($"/admin/orders/{order.Entity.OrderId}", orderItem.AdminUrl);
    }

    [Fact]
    public async Task Should_Scope_System_Admin_To_Selected_Org()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(title: $"Her {token}", organization: org.Entity,
            status: EventInfo.EventInfoStatus.Draft);
        using var otherEvent = await scope.CreateEventAsync(title: $"Der {token}", organization: otherOrg.Entity,
            status: EventInfo.EventInfoStatus.Draft);
        using var member = await scope.CreateUserAsync(givenName: token, organization: org.Entity);
        using var outsider = await scope.CreateUserAsync(givenName: token, organization: otherOrg.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var result = await SearchAsync(client, token, org.Entity.OrganizationId);

        var evtItem = Assert.Single(Group(result, SearchResultType.Event).Items);
        Assert.Equal(evt.Entity.EventInfoId.ToString(), evtItem.Id);
        var userItem = Assert.Single(Group(result, SearchResultType.User).Items);
        Assert.Equal(member.Entity.Id.ToString(), userItem.Id);
    }

    [Fact]
    public async Task Should_Give_No_Admin_Results_When_System_Admin_Has_No_Org_Selected()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateUserAsync(givenName: token, organization: org.Entity);

        var result = await SearchAsync(_factory.CreateClient().AuthenticatedAsSystemAdmin(), token);

        Assert.DoesNotContain(result.Groups, g => g.Type == SearchResultType.User);
    }

    [Fact]
    public async Task Should_Limit_Items_Per_Group_And_Report_Total()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var e1 = await scope.CreateEventAsync(title: $"1 {token}");
        using var e2 = await scope.CreateEventAsync(title: $"2 {token}");
        using var e3 = await scope.CreateEventAsync(title: $"3 {token}");

        var result = await SearchAsync(_factory.CreateClient(), token, extra: "&limit=2&types=Event");

        var group = Assert.Single(result.Groups);
        Assert.Equal(SearchResultType.Event, group.Type);
        Assert.Equal(2, group.Items.Count);
        Assert.Equal(3, group.Total);

        result = await SearchAsync(_factory.CreateClient(), token);
        Assert.Equal(3, Group(result, SearchResultType.Event).Total);
    }

    [Fact]
    public async Task Should_Ignore_Types_The_Caller_May_Not_See()
    {
        var result = await SearchAsync(_factory.CreateClient(), NewToken(), extra: "&types=User&types=Order");
        Assert.Empty(result.Groups);
    }

    [Fact]
    public async Task Should_Treat_Like_Wildcards_As_Text()
    {
        var token = NewToken();
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync(title: $"Kurs {token}");

        var result = await SearchAsync(_factory.CreateClient(), "%%");
        Assert.DoesNotContain(Group(result, SearchResultType.Event).Items,
            i => i.Id == evt.Entity.EventInfoId.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("   a   ")]
    public async Task Should_Reject_Too_Short_Query(string query)
    {
        var response = await _factory.CreateClient().GetAsync($"/v3/search?q={Uri.EscapeDataString(query)}");
        response.CheckBadRequest();
    }

    [Theory]
    [InlineData("&limit=0")]
    [InlineData("&limit=21")]
    public async Task Should_Reject_Invalid_Limit(string extra)
    {
        var response = await _factory.CreateClient().GetAsync($"/v3/search?q=kurs{extra}");
        response.CheckBadRequest();
    }

    [Fact]
    public async Task Should_Reject_Too_Long_Query()
    {
        var response = await _factory.CreateClient().GetAsync($"/v3/search?q={new string('a', 101)}");
        response.CheckBadRequest();
    }
}
