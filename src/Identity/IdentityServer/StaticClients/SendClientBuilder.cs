using Bit.Core.Auth.IdentityServer;
using Bit.Core.Enums;
using Bit.Core.Settings;
using Bit.Identity.IdentityServer.Enums;
using Bit.Identity.IdentityServer.Protocol;

namespace Bit.Identity.IdentityServer.StaticClients;

public static class SendClientBuilder
{
    public static Client Build(GlobalSettings globalSettings)
    {
        return new Client()
        {
            ClientId = BitwardenClient.Send,
            AllowedGrantTypes = [CustomGrantTypes.SendAccess],
            AccessTokenLifetime = 60 * globalSettings.SendAccessTokenLifetimeInMinutes,

            // Do not allow refresh tokens to be issued.
            AllowOfflineAccess = false,

            // Send is a public anonymous client, so no secret is required (or really possible to use securely).
            RequireClientSecret = false,

            // Setup API scopes that the client can request in the scope property of the token request.
            AllowedScopes = [ApiScopes.ApiSendAccess],
        };
    }
}
