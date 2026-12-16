#nullable enable
using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Eventuras.Services.PowerOffice;

/// <summary>Access tokens per PowerOffice client, kept until shortly before they expire.</summary>
public sealed class PowerOfficeTokenCache(TimeProvider? timeProvider = null)
{
    // PowerOffice tokens last 20 minutes; renew a minute early to allow for clock skew.
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<string, CachedToken> _tokens = new();
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    public string? Get(PowerOfficeEnvironment environment, PowerOfficeCredentials credentials) =>
        _tokens.TryGetValue(Key(environment, credentials), out var token) && _time.GetUtcNow() < token.Expires
            ? token.Value
            : null;

    public void Set(PowerOfficeEnvironment environment, PowerOfficeCredentials credentials, string token,
        int expiresInSeconds)
    {
        var margin = TimeSpan.FromSeconds(Math.Min(ExpiryMargin.TotalSeconds, expiresInSeconds / 2.0));
        _tokens[Key(environment, credentials)] =
            new CachedToken(token, _time.GetUtcNow() + TimeSpan.FromSeconds(expiresInSeconds) - margin);
    }

    public void Remove(PowerOfficeEnvironment environment, PowerOfficeCredentials credentials) =>
        _tokens.TryRemove(Key(environment, credentials), out _);

    // Hashed so the cache holds no keys in clear text.
    private static string Key(PowerOfficeEnvironment environment, PowerOfficeCredentials credentials) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{environment}\n{credentials.ApplicationKey}\n{credentials.ClientKey}")));

    private sealed record CachedToken(string Value, DateTimeOffset Expires);
}
