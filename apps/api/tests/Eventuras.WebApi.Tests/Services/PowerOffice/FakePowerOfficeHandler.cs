#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Services.PowerOffice;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

/// <summary>Stands in for PowerOffice: answers the token call itself and the rest from a script.</summary>
internal sealed class FakePowerOfficeHandler : HttpMessageHandler
{
    private readonly Queue<Func<RecordedRequest, HttpResponseMessage>> _responses = new();

    public List<RecordedRequest> Requests { get; } = [];
    public IEnumerable<RecordedRequest> ApiRequests => Requests.Where(r => !r.IsTokenRequest);
    public int TokenRequests => Requests.Count(r => r.IsTokenRequest);
    public int TokenExpiresIn { get; set; } = 1200;

    public FakePowerOfficeHandler Respond(HttpStatusCode status, string json = "{}")
    {
        _responses.Enqueue(_ => Json(status, json));
        return this;
    }

    public FakePowerOfficeHandler Respond(Func<RecordedRequest, HttpResponseMessage> respond)
    {
        _responses.Enqueue(respond);
        return this;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var recorded = new RecordedRequest(
            request.Method,
            request.RequestUri!,
            request.Headers.Authorization?.ToString(),
            request.Headers.TryGetValues(PowerOfficeClient.SubscriptionKeyHeader, out var keys)
                ? keys.Single()
                : null,
            request.Content?.Headers.ContentType?.MediaType,
            request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken));
        Requests.Add(recorded);

        if (recorded.IsTokenRequest)
        {
            return Json(HttpStatusCode.OK,
                $$"""{"access_token":"token-{{TokenRequests}}","token_type":"bearer","expires_in":{{TokenExpiresIn}}}""");
        }

        if (_responses.Count == 0)
        {
            throw new InvalidOperationException($"Unexpected request {request.Method} {request.RequestUri}");
        }

        return _responses.Dequeue()(recorded);
    }
}

internal sealed record RecordedRequest(
    HttpMethod Method,
    Uri Uri,
    string? Authorization,
    string? SubscriptionKey,
    string? ContentType,
    string? Body)
{
    public bool IsTokenRequest => Uri.AbsolutePath.EndsWith("/OAuth/Token", StringComparison.OrdinalIgnoreCase);
    public string PathAndQuery => Uri.PathAndQuery;
}

internal static class FakePowerOffice
{
    public static readonly PowerOfficeCredentials Credentials = new("app-key", "client-key", "subscription-key");

    public static PowerOfficeClient Client(FakePowerOfficeHandler handler, PowerOfficeTokenCache? tokens = null,
        List<TimeSpan>? delays = null) =>
        new(new HttpClient(handler),
            new PowerOfficeOptions { Environment = PowerOfficeEnvironment.Demo },
            tokens ?? new PowerOfficeTokenCache(),
            Credentials,
            (delay, _) =>
            {
                delays?.Add(delay);
                return Task.CompletedTask;
            });
}
