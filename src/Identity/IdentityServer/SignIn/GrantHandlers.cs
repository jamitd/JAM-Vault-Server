using System.Security.Claims;
using Bit.Core.Auth.Identity;
using Bit.Identity.IdentityServer.Protocol;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Swaps the handle that the app sent for the stored contents of the refresh token or authorization code. OpenIddict
/// then checks the contents: the client, the redirect address and the code verifier.
/// </summary>
internal sealed class LoadGrant(SignInGrantStore store) : IOpenIddictServerHandler<ValidateTokenContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ValidateTokenContext>()
        .UseScopedHandler<LoadGrant>()
        .SetOrder(OpenIddictServerHandlers.Protection.ResolveTokenValidationParameters.Descriptor.Order + 500)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(ValidateTokenContext context)
    {
        // This service issues nothing else that a caller could send here, so anything else is refused.
        var type = context.ValidTokenTypes.Count == 1 ? GrantTokenTypes.ToGrantType(context.ValidTokenTypes.First()) : null;
        var grant = type is null ? null : await store.FindAsync(type, context.Token);
        if (grant is null)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidToken);
            return;
        }

        TokenRequestState.Get(context.Transaction).RedeemedGrant = grant;
        context.Token = grant.Data;
    }
}

/// <summary>
/// Stores a new refresh token or authorization code, and gives the app a handle for it.
/// </summary>
/// <remarks>
/// A refresh keeps the handle that the app already has. The apps refresh from several places at once and do not all
/// store a new token, so replacing it would sign customers out.
/// </remarks>
internal sealed class StoreGrant(SignInGrantStore store) : IOpenIddictServerHandler<GenerateTokenContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<GenerateTokenContext>()
        .UseScopedHandler<StoreGrant>()
        .SetOrder(OpenIddictServerHandlers.Protection.GenerateIdentityModelToken.Descriptor.Order + 500)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(GenerateTokenContext context)
    {
        if (GrantTokenTypes.ToGrantType(context.TokenType) is not { } type)
        {
            return;
        }

        var isRefresh = type == SignInGrantTypes.RefreshToken
            && context.Request?.GrantType == OidcConstants.GrantTypes.RefreshToken;
        var handle = isRefresh ? context.Request!.RefreshToken! : SignInGrantStore.CreateHandle();
        await store.SaveAsync(new SignInGrant(
            type,
            handle,
            context.ClientId ?? throw new InvalidOperationException("A grant needs a client."),
            context.Principal.GetSubjectId(),
            context.Principal.FindFirst(JwtClaimTypes.SessionId)?.Value,
            context.Principal.GetCreationDate()!.Value.UtcDateTime,
            context.Principal.GetExpirationDate()!.Value.UtcDateTime,
            context.Token ?? throw new InvalidOperationException("The grant has no contents.")));
        context.Token = handle;
    }
}

/// <summary>
/// Sets when a refresh token expires, following the settings of its client.
/// </summary>
internal sealed class SetRefreshTokenLifetime : IOpenIddictServerHandler<ProcessSignInContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ProcessSignInContext>()
        .AddFilter<OpenIddictServerHandlerFilters.RequireRefreshTokenGenerated>()
        .UseSingletonHandler<SetRefreshTokenLifetime>()
        .SetOrder(OpenIddictServerHandlers.PrepareRefreshTokenPrincipal.Descriptor.Order + 500)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public ValueTask HandleAsync(ProcessSignInContext context)
    {
        var state = TokenRequestState.Get(context.Transaction);
        var now = context.Options.TimeProvider.GetUtcNow();
        var created = state.RedeemedGrant is { Type: SignInGrantTypes.RefreshToken } redeemed
            ? new DateTimeOffset(redeemed.CreationDate, TimeSpan.Zero)
            : now;
        context.RefreshTokenPrincipal!
            .SetCreationDate(created)
            .SetExpirationDate(GetExpiration(state.Client, created, now));
        return ValueTask.CompletedTask;
    }

    internal static DateTimeOffset GetExpiration(Client client, DateTimeOffset created, DateTimeOffset now)
    {
        var absolute = created.AddSeconds(client.AbsoluteRefreshTokenLifetime);
        if (client.RefreshTokenExpiration == TokenExpiration.Absolute)
        {
            return absolute;
        }

        var sliding = now.AddSeconds(client.SlidingRefreshTokenLifetime);
        return client.AbsoluteRefreshTokenLifetime > 0 && absolute < sliding ? absolute : sliding;
    }
}

internal static class GrantTokenTypes
{
    public static string? ToGrantType(string tokenType) => tokenType switch
    {
        OpenIddictConstants.TokenTypeIdentifiers.RefreshToken => SignInGrantTypes.RefreshToken,
        OpenIddictConstants.TokenTypeIdentifiers.Private.AuthorizationCode => SignInGrantTypes.AuthorizationCode,
        _ => null,
    };
}
