namespace Eventuras.Services.PowerOffice;

/// <summary>
///     The keys for one PowerOffice client: the application key and client key form the
///     OAuth client id and secret, and the subscription key goes on every v2 call.
/// </summary>
public sealed record PowerOfficeCredentials(string ApplicationKey, string ClientKey, string SubscriptionKey)
{
    // Keep the keys out of logs and exception messages.
    public override string ToString() => nameof(PowerOfficeCredentials);
}
