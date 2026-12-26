using Bit.Core.Auth.Identity;
using Bit.Identity.IdentityServer.Protocol;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Authenticates the client, and checks that it may ask for this grant type and these scopes.
/// </summary>
internal sealed class ValidateTokenRequest(IClientStore clientStore, ClientAssertionValidator assertionValidator)
    : IOpenIddictServerHandler<ValidateTokenRequestContext>
{
    // Before every built-in check, so nothing is looked up for a client that is not known yet.
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ValidateTokenRequestContext>()
        .UseScopedHandler<ValidateTokenRequest>()
        .SetOrder(int.MinValue + 50_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(ValidateTokenRequestContext context)
    {
        var state = TokenRequestState.Get(context.Transaction);
        var error = await AuthenticateClientAsync(context, state)
            ?? CheckGrantType(context, state.Client)
            ?? CheckScopes(context, state)
            ?? CheckGrantParameters(context, state);
        if (error is not null)
        {
            context.Reject(error);
        }
    }

    private async Task<string?> AuthenticateClientAsync(ValidateTokenRequestContext context, TokenRequestState state)
    {
        if (context.Request.ClientId is null or { Length: 0 or > InputLimits.ClientId }
            || state.ClientSecret?.Length > InputLimits.ClientSecret)
        {
            return OidcConstants.TokenErrors.InvalidRequest;
        }

        var client = await clientStore.FindClientByIdAsync(context.Request.ClientId, context.CancellationToken);
        if (client is not { Enabled: true } || !await IsAuthenticAsync(client, state, context.CancellationToken))
        {
            return OidcConstants.TokenErrors.InvalidClient;
        }

        state.Client = client;
        // The store may accept another spelling of the id. Tokens and grants always carry the client's own.
        context.Request.ClientId = client.ClientId;
        return null;
    }

    private async Task<bool> IsAuthenticAsync(Client client, TokenRequestState state, CancellationToken ct)
    {
        if (client.AssertionKeys.Count > 0)
        {
            return await assertionValidator.IsValidAsync(client, state.Form, ct);
        }

        return !client.RequireClientSecret || ClientSecretValidator.IsValid(client, state.ClientSecret);
    }

    private static string? CheckGrantType(ValidateTokenRequestContext context, Client client)
    {
        var grantType = context.Request.GrantType;
        if (grantType is null or { Length: 0 or > InputLimits.GrantType }
            || !context.Options.GrantTypes.Contains(grantType))
        {
            return OidcConstants.TokenErrors.UnsupportedGrantType;
        }

        var isAllowed = grantType == OidcConstants.GrantTypes.RefreshToken
            // Whether the client may redeem this very token is checked against the token.
            || client.AllowedGrantTypes.Contains(grantType);
        return isAllowed ? null : OidcConstants.TokenErrors.UnauthorizedClient;
    }

    private static string? CheckScopes(ValidateTokenRequestContext context, TokenRequestState state)
    {
        // A redeemed grant brings its own scopes.
        if (context.Request.GrantType is OidcConstants.GrantTypes.RefreshToken
            or OidcConstants.GrantTypes.AuthorizationCode)
        {
            return null;
        }

        // Client credentials can be used again at any time, so a refresh token would only add risk.
        var allowOfflineAccess = context.Request.GrantType != OidcConstants.GrantTypes.ClientCredentials;
        var requested = state.Form[OidcConstants.TokenRequest.Scope];
        if (string.IsNullOrWhiteSpace(requested))
        {
            state.Scopes = ScopeParser.GetAll(state.Client, allowOfflineAccess);
            return state.Scopes.Length > 0 ? null : OidcConstants.TokenErrors.InvalidScope;
        }

        if (!ScopeParser.TryParse(requested, state.Client, allowOfflineAccess, out var scopes))
        {
            return OidcConstants.TokenErrors.InvalidScope;
        }

        state.Scopes = scopes;
        return null;
    }

    private static string? CheckGrantParameters(ValidateTokenRequestContext context, TokenRequestState state)
    {
        switch (context.Request.GrantType)
        {
            case OidcConstants.GrantTypes.Password:
                var userName = state.Form[OidcConstants.TokenRequest.UserName];
                var password = state.Form[OidcConstants.TokenRequest.Password];
                return string.IsNullOrWhiteSpace(userName) || userName.Length > InputLimits.UserName
                    || password?.Length > InputLimits.Password
                        ? OidcConstants.TokenErrors.InvalidGrant
                        : null;

            case OidcConstants.GrantTypes.RefreshToken:
                if (string.IsNullOrWhiteSpace(context.Request.RefreshToken))
                {
                    return OidcConstants.TokenErrors.InvalidRequest;
                }
                return context.Request.RefreshToken.Length > InputLimits.GrantHandle
                    ? OidcConstants.TokenErrors.InvalidGrant
                    : null;

            case OidcConstants.GrantTypes.AuthorizationCode:
                if (context.Request.Code is null or { Length: 0 or > InputLimits.GrantHandle })
                {
                    return OidcConstants.TokenErrors.InvalidGrant;
                }
                if (string.IsNullOrEmpty(context.Request.RedirectUri))
                {
                    return OidcConstants.TokenErrors.UnauthorizedClient;
                }
                return context.Request.CodeVerifier is
                {
                    Length: >= InputLimits.CodeVerifierMinimum and <= InputLimits.CodeVerifierMaximum,
                }
                    ? null
                    : OidcConstants.TokenErrors.InvalidGrant;

            default:
                return null;
        }
    }
}
