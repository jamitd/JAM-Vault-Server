using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Bit.Core.Auth.Identity;
using Bit.Core.Auth.IdentityServer;
using Bit.Identity.IdentityServer.SignIn;
using Bit.IntegrationTestCommon.Factories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace Bit.IntegrationTestCommon;

/// <summary>
/// Gets SSO authorization codes from the Identity host's real authorize endpoint, for a user whose login cookie is
/// already there. A token request then redeems them exactly as after a real SSO login.
/// </summary>
public static class SsoAuthorizationCodeTestHelpers
{
    public const string ClientId = "web";
    public const string RedirectUri = "https://localhost:8080/sso-connector.html";

    /// <summary>
    /// Gets an authorization code for an SSO login by <paramref name="userId"/> through
    /// <paramref name="organizationId"/>, and returns the code that a client sends to the token endpoint.
    /// </summary>
    /// <param name="codeVerifier">The PKCE verifier that the token request must send as <c>code_verifier</c>.</param>
    public static async Task<string> GetSsoAuthorizationCodeAsync(
        this IdentityApplicationFactory factory,
        Guid userId,
        string email,
        Guid organizationId,
        string codeVerifier)
    {
        var (cookieName, cookieValue) = await ExternalCookieTestHelpers.SignInCookieAsync(factory.Services,
            AuthenticationSchemes.IdentityLoginCookie, BuildSsoSubject(userId, email, organizationId),
            new AuthenticationProperties());

        var authorize = await factory.Server.GetAsync("/connect/authorize", httpContext =>
        {
            httpContext.Request.QueryString = QueryString.Create(new Dictionary<string, string?>
            {
                ["client_id"] = ClientId,
                ["redirect_uri"] = RedirectUri,
                ["response_type"] = "code",
                ["scope"] = "api offline_access",
                ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier))),
                ["code_challenge_method"] = OidcConstants.CodeChallengeMethods.Sha256,
            });
            httpContext.Request.Headers.Cookie = $"{cookieName}={cookieValue}";
        });

        var location = new Uri(authorize.Response.Headers.Location.ToString());
        return QueryHelpers.ParseQuery(location.Query)["code"].ToString();
    }

    private static ClaimsPrincipal BuildSsoSubject(Guid userId, string email, Guid organizationId) =>
        LoginPrincipal.Create(userId.ToString(), email, AuthenticationSchemes.IdentitySsoOidc,
        [
            new Claim("organizationId", organizationId.ToString()),
            new Claim(JwtClaimTypes.SessionId, "SOMETHING"),
        ]);
}
