using System.Security.Claims;

namespace Bit.Identity.IdentityServer.Protocol;

/// <summary>
/// An app or machine credential that may request tokens, and what it may ask for.
/// </summary>
public class Client
{
    public string ClientId { get; set; } = null!;
    public bool Enabled { get; set; } = true;
    public ICollection<string> AllowedGrantTypes { get; set; } = [];
    public ICollection<string> AllowedScopes { get; set; } = [];

    /// <summary>
    /// Whether the client may ask for the <c>offline_access</c> scope, and so for refresh tokens.
    /// </summary>
    public bool AllowOfflineAccess { get; set; }

    /// <summary>
    /// Whether the client must prove who it is. Apps on customers' devices cannot keep a secret, so they do not.
    /// </summary>
    public bool RequireClientSecret { get; set; } = true;

    public ICollection<Secret> ClientSecrets { get; set; } = [];

    /// <summary>
    /// Public keys of a client that signs in with a signed assertion. A client that has any cannot use a secret.
    /// </summary>
    public ICollection<AssertionKey> AssertionKeys { get; set; } = [];

    /// <summary>
    /// The only addresses that the authorize endpoint sends a code to. Compared exactly.
    /// </summary>
    public ICollection<string> RedirectUris { get; set; } = [];

    /// <summary>
    /// Lifetime of access tokens, in seconds.
    /// </summary>
    public int AccessTokenLifetime { get; set; } = 3600;

    public TokenExpiration RefreshTokenExpiration { get; set; } = TokenExpiration.Absolute;

    /// <summary>
    /// With sliding expiration, how many seconds a refresh token stays valid after its last use.
    /// </summary>
    public int SlidingRefreshTokenLifetime { get; set; }

    /// <summary>
    /// How many seconds after sign-in a refresh token expires however often it is used. With sliding expiration,
    /// 0 sets no such limit.
    /// </summary>
    public int AbsoluteRefreshTokenLifetime { get; set; }

    /// <summary>
    /// Claims about the client itself. They go into its client credentials access tokens.
    /// </summary>
    public ICollection<ClientClaim> Claims { get; set; } = [];

    /// <summary>
    /// Put in front of the type of each of <see cref="Claims"/>, to keep them apart from a user's claims.
    /// </summary>
    public string? ClientClaimsPrefix { get; set; } = "client_";

    /// <summary>
    /// Values that the request validators need and that never go into a token.
    /// </summary>
    public IDictionary<string, string> Properties { get; set; } = new Dictionary<string, string>();
}

public record ClientClaim(string Type, string Value, string ValueType = ClaimValueTypes.String);

/// <param name="Value">The base64 SHA-256 hash of the secret. Never the secret itself.</param>
public record Secret(string Value);

/// <param name="Value">A public key as base64 SubjectPublicKeyInfo.</param>
public record AssertionKey(string Value);

public enum TokenExpiration
{
    Sliding,
    Absolute,
}

public static class GrantType
{
    public const string ResourceOwnerPassword = "password";
    public const string AuthorizationCode = "authorization_code";
    public const string ClientCredentials = "client_credentials";
}

public static class GrantTypes
{
    public static ICollection<string> ClientCredentials => [GrantType.ClientCredentials];
}
