namespace Bit.Core.Partner;

/// <summary>
/// Settings for the customer portal connection, read from <c>globalSettings:partner</c>.
/// </summary>
public class PartnerSettings
{
    private const string _secretPrefix = "whsec_";
    private const int _minimumSecretBytes = 24;

    /// <summary>The connection does not exist, as far as a caller can tell, until this is on.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The portal server's IP addresses, separated by commas. No call is accepted while this is empty.
    /// </summary>
    public string AllowedIpAddresses { get; set; } = string.Empty;

    /// <summary>
    /// The public keys the portal signs in with, separated by commas. Each is a P-256 key as base64: the text between
    /// the BEGIN and END lines of a public key file. Two at most, so that a key can be changed without a break.
    /// Nobody can sign in while this is empty.
    /// </summary>
    public string PublicKeys { get; set; } = string.Empty;

    /// <summary>The portal's HTTPS address for events. No events are sent while this is empty.</summary>
    public string EventsUrl { get; set; } = string.Empty;

    /// <summary>
    /// The secret that events are signed with: <c>whsec_</c> followed by at least 24 random bytes in base64.
    /// </summary>
    public string EventsSecret { get; set; } = string.Empty;

    public bool SendsEvents => EventsUrl.Length > 0;

    public Uri GetEventsUrl() =>
        Uri.TryCreate(EventsUrl, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
            ? url
            : throw new InvalidOperationException("globalSettings:partner:eventsUrl must be an https address.");

    public byte[] GetEventsSecret()
    {
        var secret = new byte[EventsSecret.Length];
        return EventsSecret.StartsWith(_secretPrefix, StringComparison.Ordinal) &&
            Convert.TryFromBase64String(EventsSecret[_secretPrefix.Length..], secret, out var length) &&
            length >= _minimumSecretBytes
                ? secret[..length]
                : throw new InvalidOperationException(
                    "globalSettings:partner:eventsSecret must be whsec_ and at least 24 bytes in base64.");
    }
}
