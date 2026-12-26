namespace Bit.Core.Auth.Identity;

/// <summary>
/// Names and values that OAuth 2.0 (RFC 6749), PKCE (RFC 7636) and OpenID Connect define and the sign-in service uses.
/// </summary>
public static class OidcConstants
{
    public static class TokenRequest
    {
        public const string GrantType = "grant_type";
        public const string ClientId = "client_id";
        public const string ClientSecret = "client_secret";
        public const string Scope = "scope";
        public const string UserName = "username";
        public const string Password = "password";
        public const string RefreshToken = "refresh_token";
        public const string Code = "code";
        public const string CodeVerifier = "code_verifier";
        public const string RedirectUri = "redirect_uri";
        public const string ClientAssertion = "client_assertion";
        public const string ClientAssertionType = "client_assertion_type";
    }

    public static class TokenResponse
    {
        public const string AccessToken = "access_token";
        public const string ExpiresIn = "expires_in";
        public const string TokenType = "token_type";
        public const string RefreshToken = "refresh_token";
        public const string Scope = "scope";
        public const string Error = "error";
        public const string ErrorDescription = "error_description";
        public const string BearerTokenType = "Bearer";
    }

    public static class GrantTypes
    {
        public const string Password = "password";
        public const string AuthorizationCode = "authorization_code";
        public const string ClientCredentials = "client_credentials";
        public const string RefreshToken = "refresh_token";
    }

    public static class TokenErrors
    {
        public const string InvalidRequest = "invalid_request";
        public const string InvalidClient = "invalid_client";
        public const string InvalidGrant = "invalid_grant";
        public const string InvalidScope = "invalid_scope";
        public const string UnauthorizedClient = "unauthorized_client";
        public const string UnsupportedGrantType = "unsupported_grant_type";
    }

    public static class CodeChallengeMethods
    {
        public const string Sha256 = "S256";
    }

    public static class StandardScopes
    {
        public const string OfflineAccess = "offline_access";
    }
}
