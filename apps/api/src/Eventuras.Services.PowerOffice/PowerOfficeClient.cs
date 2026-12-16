#nullable enable
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Eventuras.Services.PowerOffice;

/// <summary>
///     A small typed client for the PowerOffice Go v2 API: client credentials auth with
///     cached tokens, the subscription key on every call, and retries when throttled.
/// </summary>
public partial class PowerOfficeClient
{
    public const string HttpClientName = "PowerOffice";
    public const string SubscriptionKeyHeader = "Ocp-Apim-Subscription-Key";

    // PowerOffice allows 10 requests per second per subscription key and asks for a wait of at least 1 s on 429.
    private const int MaxAttempts = 4;
    private static readonly TimeSpan MinRetryDelay = TimeSpan.FromSeconds(1);

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = null,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly PowerOfficeCredentials _credentials;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly HttpClient _http;
    private readonly PowerOfficeOptions _options;
    private readonly PowerOfficeTokenCache _tokens;

    public PowerOfficeClient(HttpClient http, PowerOfficeOptions options, PowerOfficeTokenCache tokens,
        PowerOfficeCredentials credentials, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        _credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
        _delay = delay ?? Task.Delay;
    }

    // v2 answers a filtered list with no matches with 204 No Content instead of [].
    internal async Task<List<T>> GetListAsync<T>(string path, CancellationToken cancellationToken = default) =>
        await SendAsync(HttpMethod.Get, path, cancellationToken: cancellationToken, noContent: () => new List<T>());

    internal async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null,
        string contentType = "application/json", CancellationToken cancellationToken = default,
        Func<T>? noContent = null)
    {
        var uri = new Uri(_options.ApiBaseUrl, path);
        var renewedToken = false;

        while (true)
        {
            var token = await GetTokenAsync(cancellationToken);
            using var response = await SendWithRetryAsync(() =>
            {
                var request = new HttpRequestMessage(method, uri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                if (body != null)
                {
                    request.Content = JsonContent.Create(body, body.GetType(),
                        new MediaTypeHeaderValue(contentType), Json);
                }

                return request;
            }, cancellationToken);

            // A token can be revoked before it expires; fetch a new one once.
            if (response.StatusCode == HttpStatusCode.Unauthorized && !renewedToken)
            {
                _tokens.Remove(_options.Environment, _credentials);
                renewedToken = true;
                continue;
            }

            await EnsureSuccessAsync(response, method, path, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NoContent && noContent != null)
            {
                return noContent();
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
                   ?? throw new PowerOfficeApiException(response.StatusCode,
                       $"PowerOffice returned an empty response to {method} {path}.");
        }
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var cached = _tokens.Get(_options.Environment, _credentials);
        if (cached != null)
        {
            return cached;
        }

        var basic = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{_credentials.ApplicationKey}:{_credentials.ClientKey}"));

        using var response = await SendWithRetryAsync(() => new HttpRequestMessage(HttpMethod.Post, _options.TokenUrl)
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Basic", basic) },
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("grant_type", "client_credentials")])
        }, cancellationToken);

        await EnsureSuccessAsync(response, HttpMethod.Post, "OAuth/Token", cancellationToken);
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(Json, cancellationToken);
        if (string.IsNullOrEmpty(token?.AccessToken))
        {
            throw new PowerOfficeApiException(response.StatusCode, "PowerOffice returned no access token.");
        }

        _tokens.Set(_options.Environment, _credentials, token.AccessToken, token.ExpiresIn);
        return token.AccessToken;
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(Func<HttpRequestMessage> createRequest,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = createRequest();
            request.Headers.Add(SubscriptionKeyHeader, _credentials.SubscriptionKey);
            var response = await _http.SendAsync(request, cancellationToken);

            // 503 is PowerOffice's throughput limit on create endpoints; nothing was saved.
            var throttled = response.StatusCode is HttpStatusCode.TooManyRequests
                or HttpStatusCode.ServiceUnavailable;
            if (!throttled || attempt == MaxAttempts)
            {
                return response;
            }

            var wait = response.Headers.RetryAfter?.Delta is { } delta && delta > MinRetryDelay
                ? delta
                : MinRetryDelay;
            response.Dispose();
            await _delay(wait, cancellationToken);
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, HttpMethod method, string path,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var reason = DescribeError(body);
        throw new PowerOfficeApiException(response.StatusCode,
            $"PowerOffice {method} {path} failed with {(int)response.StatusCode} {response.StatusCode}" +
            (reason == null ? "." : $": {reason}"));
    }

    // PowerOffice answers with ProblemDetails, OAuth errors or APIM's { statusCode, message }.
    internal static string? DescribeError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var parts = new List<string>();
            foreach (var name in new[] { "Title", "Detail", "message", "error", "error_description" })
            {
                foreach (var property in doc.RootElement.EnumerateObject())
                {
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                        && property.Value.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(property.Value.GetString()))
                    {
                        parts.Add(property.Value.GetString()!);
                    }
                }
            }

            if (doc.RootElement.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in errors.EnumerateObject())
                {
                    parts.Add($"{field.Name}: {field.Value}");
                }
            }

            return parts.Count == 0 ? null : string.Join(" ", parts);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
