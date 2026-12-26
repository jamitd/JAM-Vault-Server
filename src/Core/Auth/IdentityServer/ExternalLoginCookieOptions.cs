using Microsoft.AspNetCore.Http;

namespace Bit.Core.Auth.IdentityServer;

/// <summary>
/// How the cookies that hold an external login ticket are written.
/// </summary>
public class ExternalLoginCookieOptions
{
    /// <summary>
    /// The identity provider posts back from its own site, so the cookie must also go along with cross-site requests.
    /// </summary>
    public SameSiteMode SameSite { get; set; } = SameSiteMode.None;
}
