using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using Bit.Core.Auth.Identity;
using Microsoft.IdentityModel.Tokens;

namespace Bit.Core.Billing.Licenses.Services;

/// <summary>
/// Signs the claims of a license. <see cref="Billing.Services.LicensingService"/> checks the result, so both the
/// server and the offline signing tool create tokens here.
/// </summary>
public static class LicenseTokenGenerator
{
    public const string Issuer = "bitwarden";

    public static string Generate(X509Certificate2 certificate, List<Claim> claims, string audience, DateTime expires)
    {
        if (claims.All(claim => claim.Type != JwtClaimTypes.JwtId))
        {
            claims.Add(new Claim(JwtClaimTypes.JwtId, Guid.NewGuid().ToString()));
        }

        var securityKey = new RsaSecurityKey(certificate.GetRSAPrivateKey());
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = Issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow,
            Expires = expires,
            SigningCredentials = new SigningCredentials(securityKey, SecurityAlgorithms.RsaSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }
}
