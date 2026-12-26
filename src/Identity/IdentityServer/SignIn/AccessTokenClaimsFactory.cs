using System.Security.Claims;
using Bit.Core.Auth.Identity;
using Bit.Identity.IdentityServer.Protocol;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Collects the claims of an access token.
/// </summary>
internal sealed class AccessTokenClaimsFactory(IProfileService profileService)
{
    /// <summary>
    /// The claims about the sign-in itself. They come from the grant and never from the profile service.
    /// </summary>
    private static readonly string[] _signInClaimTypes =
    [
        JwtClaimTypes.Subject,
        JwtClaimTypes.AuthenticationTime,
        JwtClaimTypes.IdentityProvider,
        JwtClaimTypes.AuthenticationMethod,
        JwtClaimTypes.SessionId,
    ];

    /// <summary>
    /// Claim types that say what a token is worth. Only the sign-in service sets them.
    /// </summary>
    private static readonly HashSet<string> _protocolClaimTypes = new(StringComparer.Ordinal)
    {
        "iss", "aud", "exp", "nbf", "iat", "cnf", "nonce", "at_hash", "c_hash", "azp",
        JwtClaimTypes.JwtId,
        JwtClaimTypes.ClientId,
        JwtClaimTypes.Scope,
    };

    public async Task<IReadOnlyCollection<Claim>> CreateAsync(ValidatedTokenRequest request, string[] scopes,
        CancellationToken ct)
    {
        List<Claim> claims =
        [
            new(JwtClaimTypes.ClientId, request.ClientId),
            .. scopes.Select(scope => new Claim(JwtClaimTypes.Scope, scope)),
        ];

        if (request.Subject is null)
        {
            claims.AddRange(request.ClientClaims.Select(claim =>
                new Claim(request.Client.ClientClaimsPrefix + claim.Type, claim.Value, claim.ValueType))
                .Where(claim => !_protocolClaimTypes.Contains(claim.Type)));
        }
        else
        {
            claims.AddRange(request.Subject.Claims.Where(claim => _signInClaimTypes.Contains(claim.Type)));

            var profile = new ProfileDataRequestContext { Subject = request.Subject, Client = request.Client };
            await profileService.GetProfileDataAsync(profile, ct);
            claims.AddRange(profile.IssuedClaims.Where(claim =>
                !_signInClaimTypes.Contains(claim.Type) && !_protocolClaimTypes.Contains(claim.Type)));
        }

        return [.. claims.DistinctBy(claim => (claim.Type, claim.Value))];
    }
}
