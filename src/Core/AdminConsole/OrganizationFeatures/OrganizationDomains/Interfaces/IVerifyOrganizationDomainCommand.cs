using Bit.Core.Entities;

namespace Bit.Core.AdminConsole.OrganizationFeatures.OrganizationDomains.Interfaces;

public interface IVerifyOrganizationDomainCommand
{
    Task<OrganizationDomain> UserVerifyOrganizationDomainAsync(OrganizationDomain organizationDomain);
    Task<OrganizationDomain> SystemVerifyOrganizationDomainAsync(OrganizationDomain organizationDomain);

    /// <summary>
    /// Verifies a domain without looking for its DNS record. The caller must already know that the organization owns
    /// the domain, and must have checked that nobody else has claimed it.
    /// </summary>
    Task<OrganizationDomain> SystemTrustOrganizationDomainAsync(OrganizationDomain organizationDomain);
}
