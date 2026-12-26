using System.Security.Claims;
using System.Security.Cryptography;
using Bit.Core.Auth.Identity;
using Bit.Identity.IdentityServer.Protocol;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// A user who signed in at an external identity provider. The login cookie holds it until the app has its code.
/// </summary>
public static class LoginPrincipal
{
    private const string ExternalAuthenticationMethod = "external";
    private const int SessionIdLengthInBytes = 16;

    /// <param name="userId">The id of the user here, not at the identity provider.</param>
    /// <param name="email">The email address of the user.</param>
    /// <param name="identityProvider">The authentication scheme that the user came through.</param>
    /// <param name="additionalClaims">More claims to keep. A session id among them is used for this session.</param>
    public static ClaimsPrincipal Create(string userId, string email, string identityProvider,
        IReadOnlyCollection<Claim> additionalClaims)
    {
        List<Claim> claims =
        [
            new(JwtClaimTypes.Subject, userId),
            new(JwtClaimTypes.Name, email),
            new(JwtClaimTypes.IdentityProvider, identityProvider),
            new(JwtClaimTypes.AuthenticationMethod, ExternalAuthenticationMethod),
            SubjectPrincipal.AuthenticationTime(DateTimeOffset.UtcNow),
            .. additionalClaims,
        ];
        if (additionalClaims.All(claim => claim.Type != JwtClaimTypes.SessionId))
        {
            claims.Add(new Claim(JwtClaimTypes.SessionId,
                Convert.ToHexString(RandomNumberGenerator.GetBytes(SessionIdLengthInBytes))));
        }
        return SubjectPrincipal.Create(claims);
    }
}
