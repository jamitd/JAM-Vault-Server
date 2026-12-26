using System.Globalization;
using System.Security.Claims;
using Bit.Core.Auth.Identity;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Puts the claims of <see cref="AccessTokenClaimsFactory"/> into the access token, in the shape the apps and the API
/// know. OpenIddict then signs it.
/// </summary>
internal sealed class WriteAccessToken : IOpenIddictServerHandler<GenerateTokenContext>
{
    /// <summary>
    /// Claims that are a list even when there is only one value.
    /// </summary>
    private static readonly string[] _listClaimTypes = [JwtClaimTypes.Scope, JwtClaimTypes.AuthenticationMethod];

    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<GenerateTokenContext>()
        .UseSingletonHandler<WriteAccessToken>()
        .SetOrder(OpenIddictServerHandlers.Protection.AttachTokenMetadata.Descriptor.Order + 500)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public ValueTask HandleAsync(GenerateTokenContext context)
    {
        if (context.TokenType != OpenIddictConstants.TokenTypeIdentifiers.AccessToken)
        {
            return ValueTask.CompletedTask;
        }

        var descriptor = context.SecurityTokenDescriptor;
        descriptor.Subject = null;
        descriptor.Claims = TokenRequestState.Get(context.Transaction).AccessTokenClaims
            .GroupBy(claim => claim.Type)
            .ToDictionary(group => group.Key, ToJsonValue);
        descriptor.Claims[JwtClaimTypes.JwtId] = Guid.NewGuid().ToString("N").ToUpperInvariant();
        descriptor.Issuer = IssuerFormat.WithoutTrailingSlash(context.Options.Issuer!);
        descriptor.NotBefore = descriptor.IssuedAt;
        return ValueTask.CompletedTask;
    }

    private static object ToJsonValue(IGrouping<string, Claim> claims)
    {
        var values = claims.Select(ToJsonValue).ToArray();
        return values.Length > 1 || _listClaimTypes.Contains(claims.Key) ? values : values[0];
    }

    private static object ToJsonValue(Claim claim) => claim.ValueType switch
    {
        ClaimValueTypes.Boolean => bool.Parse(claim.Value),
        ClaimValueTypes.Integer or ClaimValueTypes.Integer32 or ClaimValueTypes.Integer64 =>
            long.Parse(claim.Value, CultureInfo.InvariantCulture),
        _ => claim.Value,
    };
}
