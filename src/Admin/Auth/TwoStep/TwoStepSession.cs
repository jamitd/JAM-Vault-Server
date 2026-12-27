using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Bit.Admin.Auth.TwoStep;

/// <summary>
/// Remembers an admin between the two steps of signing in, in a short-lived cookie that opens no pages.
/// </summary>
/// <param name="ReturnUrl">The page that the admin asked for.</param>
/// <param name="IsPersistent">Whether the final session outlives the browser.</param>
/// <param name="IdToken">Set when the first step was single sign-on.</param>
/// <param name="Recovered">True when the admin used their recovery code, so a new app may replace the old one.</param>
public record TwoStepSession(string Email, string? ReturnUrl, bool IsPersistent, string? IdToken, bool Recovered = false)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private const string _recoveredKey = "recovered";
    private const string _returnUrlKey = "returnUrl";
    private const string _persistentKey = "persistent";
    private const string _idTokenName = "id_token";

    public static async Task<TwoStepSession?> ReadAsync(HttpContext context)
    {
        var result = await context.AuthenticateAsync(IdentityConstants.TwoFactorUserIdScheme);
        var email = result.Principal?.FindFirstValue(ClaimTypes.Email);
        if (!result.Succeeded || email is null)
        {
            return null;
        }

        var items = result.Properties.Items;
        return new TwoStepSession(
            email,
            items.TryGetValue(_returnUrlKey, out var returnUrl) ? returnUrl : null,
            items.ContainsKey(_persistentKey),
            result.Properties.GetTokenValue(_idTokenName),
            items.ContainsKey(_recoveredKey));
    }

    public Task SaveAsync(HttpContext context)
    {
        var properties = new AuthenticationProperties();
        if (ReturnUrl is not null)
        {
            properties.Items[_returnUrlKey] = ReturnUrl;
        }

        if (IsPersistent)
        {
            properties.Items[_persistentKey] = bool.TrueString;
        }

        if (Recovered)
        {
            properties.Items[_recoveredKey] = bool.TrueString;
        }

        StoreIdToken(properties);

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Email, Email)], IdentityConstants.TwoFactorUserIdScheme);
        return context.SignInAsync(
            IdentityConstants.TwoFactorUserIdScheme, new ClaimsPrincipal(identity), properties);
    }

    public static Task EndAsync(HttpContext context) =>
        context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);

    /// <summary>
    /// What the final session's cookie carries over.
    /// </summary>
    public AuthenticationProperties CreateFinalProperties()
    {
        var properties = new AuthenticationProperties { IsPersistent = IsPersistent };
        StoreIdToken(properties);
        return properties;
    }

    // Two purposes:
    //   1. It's the value we'll attach as id_token_hint on RP-initiated logout so the upstream IdP can identify the
    //      client and honor the app-level Allowed Logout URLs list.
    //   2. Its presence at logout time is what tells Logout() this was an SSO session - the passwordless flow never
    //      stores tokens, so no separate marker is needed.
    // Only id_token is stored; access/refresh tokens are unused by the Admin app and would be unnecessary attack
    // surface if the cookie were ever exfiltrated.
    private void StoreIdToken(AuthenticationProperties properties)
    {
        if (!string.IsNullOrEmpty(IdToken))
        {
            properties.StoreTokens([new AuthenticationToken { Name = _idTokenName, Value = IdToken }]);
        }
    }
}
