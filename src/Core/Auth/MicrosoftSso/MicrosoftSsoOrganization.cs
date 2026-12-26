using Bit.Core.AdminConsole.Entities;

namespace Bit.Core.Auth.MicrosoftSso;

/// <summary>
/// An organization whose members can sign in with Microsoft right now.
/// </summary>
/// <param name="TenantId">The only Microsoft tenant that the organization accepts.</param>
public record MicrosoftSsoOrganization(Organization Organization, Guid TenantId);
