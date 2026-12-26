using System.Globalization;
using System.Security.Claims;
using Bit.Core.Auth.Identity;

namespace Bit.Identity.IdentityServer.Protocol;

public static class SubjectPrincipal
{
    private const string AuthenticationType = "Bit.Identity";

    public static ClaimsPrincipal Create(IEnumerable<Claim> claims) =>
        new(new ClaimsIdentity(claims, AuthenticationType, JwtClaimTypes.Name, JwtClaimTypes.Role));

    public static Claim AuthenticationTime(DateTimeOffset time) => new(JwtClaimTypes.AuthenticationTime,
        time.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64);
}
