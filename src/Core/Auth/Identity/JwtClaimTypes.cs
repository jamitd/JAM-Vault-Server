namespace Bit.Core.Auth.Identity;

/// <summary>
/// Claim types registered for JSON Web Tokens and OpenID Connect that the access tokens use.
/// </summary>
public static class JwtClaimTypes
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Email = "email";
    public const string EmailVerified = "email_verified";
    public const string Role = "role";
    public const string AuthenticationMethod = "amr";
    public const string AuthenticationTime = "auth_time";
    public const string IdentityProvider = "idp";
    public const string SessionId = "sid";
    public const string ClientId = "client_id";
    public const string Scope = "scope";
    public const string JwtId = "jti";
}
