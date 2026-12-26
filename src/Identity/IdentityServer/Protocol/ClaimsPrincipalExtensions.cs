using System.Security.Claims;
using Bit.Core.Auth.Identity;

namespace Bit.Identity.IdentityServer.Protocol;

public static class ClaimsPrincipalExtensions
{
    /// <exception cref="InvalidOperationException">The principal has no subject.</exception>
    public static string GetSubjectId(this ClaimsPrincipal principal) =>
        principal.FindFirst(JwtClaimTypes.Subject)?.Value
        ?? throw new InvalidOperationException("The principal has no subject claim.");

    /// <summary>
    /// The name of the principal, or its subject when it has no name.
    /// </summary>
    public static string GetDisplayName(this ClaimsPrincipal principal) =>
        principal.FindFirst(JwtClaimTypes.Name)?.Value is { Length: > 0 } name
            ? name
            : principal.FindFirst(JwtClaimTypes.Subject)?.Value ?? string.Empty;
}
