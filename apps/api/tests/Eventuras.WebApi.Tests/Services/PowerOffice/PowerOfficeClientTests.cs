#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Eventuras.Services.PowerOffice;
using Xunit;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

public class PowerOfficeClientTests
{
    private sealed record Echo(string? Value);

    [Fact]
    public async Task Should_Get_Token_With_Client_Credentials_And_Subscription_Key()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.OK, """{"Value":"ok"}""");

        var result = await FakePowerOffice.Client(handler).SendAsync<Echo>(HttpMethod.Get, "Customers");

        Assert.Equal("ok", result.Value);
        var token = handler.Requests[0];
        Assert.True(token.IsTokenRequest);
        Assert.Equal("https://goapi.poweroffice.net/Demo/OAuth/Token", token.Uri.ToString());
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("app-key:client-key")),
            token.Authorization);
        Assert.Equal("grant_type=client_credentials", token.Body);
        Assert.Equal("subscription-key", token.SubscriptionKey);

        var call = handler.Requests[1];
        Assert.Equal("https://goapi.poweroffice.net/Demo/v2/Customers", call.Uri.ToString());
        Assert.Equal("Bearer token-1", call.Authorization);
        Assert.Equal("subscription-key", call.SubscriptionKey);
    }

    [Fact]
    public async Task Should_Read_No_Content_As_An_Empty_List()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(_ => new HttpResponseMessage(HttpStatusCode.NoContent))
            .Respond(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = FakePowerOffice.Client(handler);

        Assert.Empty(await client.GetCustomersByOrganizationNumberAsync("999999999"));
        Assert.Null(await client.FindProductByCodeAsync("NONE"));
    }

    [Fact]
    public void Should_Use_Production_Urls_By_Default()
    {
        var options = new PowerOfficeOptions();

        Assert.Equal("https://goapi.poweroffice.net/OAuth/Token", options.TokenUrl.ToString());
        Assert.Equal("https://goapi.poweroffice.net/v2/Customers", new Uri(options.ApiBaseUrl, "Customers").ToString());
    }

    [Fact]
    public async Task Should_Reuse_Cached_Token_Across_Clients()
    {
        var tokens = new PowerOfficeTokenCache();
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK)
            .Respond(HttpStatusCode.OK);

        await FakePowerOffice.Client(handler, tokens).SendAsync<Echo>(HttpMethod.Get, "Customers");
        await FakePowerOffice.Client(handler, tokens).SendAsync<Echo>(HttpMethod.Get, "Products");

        Assert.Equal(1, handler.TokenRequests);
    }

    [Fact]
    public void Token_Cache_Should_Expire_Shortly_Before_The_Token_Does()
    {
        var time = new ManualTimeProvider();
        var tokens = new PowerOfficeTokenCache(time);
        tokens.Set(PowerOfficeEnvironment.Demo, FakePowerOffice.Credentials, "token", 1200);

        time.Now += TimeSpan.FromSeconds(1139);
        Assert.Equal("token", tokens.Get(PowerOfficeEnvironment.Demo, FakePowerOffice.Credentials));
        Assert.Null(tokens.Get(PowerOfficeEnvironment.Production, FakePowerOffice.Credentials));
        Assert.Null(tokens.Get(PowerOfficeEnvironment.Demo, FakePowerOffice.Credentials with { ClientKey = "other" }));

        time.Now += TimeSpan.FromSeconds(1);
        Assert.Null(tokens.Get(PowerOfficeEnvironment.Demo, FakePowerOffice.Credentials));
    }

    [Fact]
    public async Task Should_Wait_And_Retry_When_Throttled()
    {
        var delays = new List<TimeSpan>();
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.TooManyRequests, """{"statusCode":"429","message":"Rate limit is exceeded."}""")
            .Respond(_ =>
            {
                var response = FakePowerOfficeHandler.Json(HttpStatusCode.TooManyRequests, "{}");
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
                    TimeSpan.FromSeconds(3));
                return response;
            })
            .Respond(HttpStatusCode.OK, """{"Value":"ok"}""");

        var result = await FakePowerOffice.Client(handler, delays: delays)
            .SendAsync<Echo>(HttpMethod.Post, "Customers", new Echo("x"));

        Assert.Equal("ok", result.Value);
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)], delays);
        Assert.All(handler.ApiRequests, r => Assert.Equal("""{"Value":"x"}""", r.Body));
    }

    [Fact]
    public async Task Should_Give_Up_After_Repeated_Throttling()
    {
        var handler = new FakePowerOfficeHandler();
        for (var i = 0; i < 4; i++)
        {
            handler.Respond(HttpStatusCode.TooManyRequests);
        }

        var ex = await Assert.ThrowsAsync<PowerOfficeApiException>(() =>
            FakePowerOffice.Client(handler).SendAsync<Echo>(HttpMethod.Get, "Customers"));

        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Equal(4, handler.ApiRequests.Count());
    }

    [Fact]
    public async Task Should_Renew_Token_Once_When_Unauthorized()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.Unauthorized)
            .Respond(HttpStatusCode.OK, """{"Value":"ok"}""");

        await FakePowerOffice.Client(handler).SendAsync<Echo>(HttpMethod.Get, "Customers");

        Assert.Equal(2, handler.TokenRequests);
        Assert.Equal("Bearer token-2", handler.ApiRequests.Last().Authorization);
    }

    [Fact]
    public async Task Should_Report_Problem_Details_Without_Keys()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.BadRequest,
            """{"Title":"Validation failed","Detail":"Organization number is not valid.","Status":400}""");

        var ex = await Assert.ThrowsAsync<PowerOfficeApiException>(() =>
            FakePowerOffice.Client(handler).SendAsync<Echo>(HttpMethod.Post, "Customers", new Echo("x")));

        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.Contains("Organization number is not valid.", ex.Message);
        Assert.DoesNotContain("client-key", ex.Message);
        Assert.DoesNotContain("subscription-key", ex.Message);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Credentials_Should_Not_Print_Keys() =>
        Assert.DoesNotContain("client-key", FakePowerOffice.Credentials.ToString());
}
