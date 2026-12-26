using System.Security.Claims;

namespace Bit.Identity.IdentityServer.Protocol;

public class ProfileDataRequestContext
{
    /// <summary>
    /// Who the access token is for.
    /// </summary>
    public ClaimsPrincipal Subject { get; set; } = null!;
    public Client Client { get; set; } = null!;

    /// <summary>
    /// The claims to put in the access token.
    /// </summary>
    public List<Claim> IssuedClaims { get; set; } = [];
}

public class IsActiveContext
{
    public ClaimsPrincipal Subject { get; set; } = null!;
    public Client Client { get; set; } = null!;

    /// <summary>
    /// False refuses the request.
    /// </summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// Decides which claims about a user go into each access token, and whether the user may still get one.
/// </summary>
public interface IProfileService
{
    Task GetProfileDataAsync(ProfileDataRequestContext context, CancellationToken ct);
    Task IsActiveAsync(IsActiveContext context, CancellationToken ct);
}
