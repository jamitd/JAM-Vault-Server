namespace Bit.Core.Auth.MicrosoftSso;

/// <summary>
/// Finds organizations whose members can sign in with Microsoft right now. Returns null when the organization does not
/// exist, is disabled, may not use single sign-on, or has not turned it on.
/// </summary>
public interface IMicrosoftSsoOrganizationQuery
{
    Task<MicrosoftSsoOrganization?> GetByIdentifierAsync(string identifier);
    Task<MicrosoftSsoOrganization?> GetByIdAsync(Guid organizationId);
}
