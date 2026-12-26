using Bit.Identity.IdentityServer.Protocol;
using Bit.Identity.IdentityServer.RequestValidators;

namespace Bit.Identity.IdentityServer;

public class ApiClient : Client
{
    public ApiClient(ApiClientConfiguration config)
    {
        ClientId = config.Id;
        AllowedGrantTypes = new[] { GrantType.ResourceOwnerPassword, GrantType.AuthorizationCode, WebAuthnGrantValidator.GrantType };

        RefreshTokenExpiration = config.ApplyAbsoluteExpirationOnRefreshToken
            ? TokenExpiration.Absolute
            : TokenExpiration.Sliding;
        SlidingRefreshTokenLifetime = config.SlidingRefreshTokenLifetimeSecondsOverride ?? (86400 * config.RefreshTokenSlidingDays);
        AbsoluteRefreshTokenLifetime = config.AbsoluteRefreshTokenLifetimeSeconds ?? 0;

        AccessTokenLifetime = config.AccessTokenLifetimeSeconds;
        AllowOfflineAccess = true;

        RequireClientSecret = false;

        if (config.RedirectUris != null)
        {
            RedirectUris = config.RedirectUris;
        }

        AllowedScopes = config.Scopes ?? new[] { "api" };
    }
}
