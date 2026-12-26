namespace Bit.Identity.IdentityServer.SignIn;

internal static class IssuerFormat
{
    /// <summary>
    /// The issuer as tokens carry it. A <see cref="Uri"/> adds a slash that the API does not expect.
    /// </summary>
    public static string WithoutTrailingSlash(Uri issuer) => issuer.AbsoluteUri.TrimEnd('/');
}
