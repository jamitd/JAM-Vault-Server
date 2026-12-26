using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Settings;

namespace Bit.Core.Partner.Queries;

public class PartnerBusinessDetailsQuery(
    IPartnerBusinessRepository partnerBusinessRepository,
    IOrganizationRepository organizationRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IAccountPlanRepository accountPlanRepository,
    IGlobalSettings globalSettings,
    TimeProvider timeProvider) : IPartnerBusinessDetailsQuery
{
    public async Task<PartnerBusinessDetails?> GetAsync(string externalId)
    {
        var business = await partnerBusinessRepository.GetByExternalIdAsync(externalId);

        // Revision 0 means that creating the business was interrupted, and the portal will send it again.
        return business is null || business.Revision == 0 ? null : await GetAsync(business);
    }

    public async Task<PartnerBusinessDetails> GetAsync(PartnerBusiness business)
    {
        var organization = await organizationRepository.GetByIdAsync(business.OrganizationId);
        if (organization is null)
        {
            return new PartnerBusinessDetails(business, PartnerVaultState.None, 0,
                [.. business.GetEmailDomains().Select(name => new PartnerDomain(name, false, null))], null, null);
        }

        var vaultState = await GetVaultStateAsync(business, organization);
        var seatsUsed = await organizationRepository.GetOccupiedSeatCountByOrganizationIdAsync(organization.Id);
        var domains = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(organization.Id);

        return new PartnerBusinessDetails(
            business,
            vaultState,
            seatsUsed.Total,
            [.. domains
                .OrderBy(d => d.DomainName, StringComparer.Ordinal)
                .Select(d => new PartnerDomain(d.DomainName, d.VerifiedDate.HasValue, d.Txt))],
            vaultState is PartnerVaultState.WaitingForDomain or PartnerVaultState.WaitingForOwner
                ? null
                : $"{globalSettings.BaseServiceUri.VaultWithHash}/organizations/{organization.Id}/members",
            domains.Any(d => d.VerifiedDate is null)
                ? $"{globalSettings.BaseServiceUri.Admin}/portal-domains/{business.ExternalId}"
                : null);
    }

    private async Task<PartnerVaultState> GetVaultStateAsync(PartnerBusiness business, Organization organization)
    {
        if (organization.Status == OrganizationStatusType.Pending)
        {
            return business.FirstOwnerEmail is null
                ? PartnerVaultState.WaitingForOwner
                : PartnerVaultState.WaitingForDomain;
        }

        var plan = await accountPlanRepository.GetByOrganizationIdAsync(organization.Id);
        return plan?.GetState(timeProvider.GetUtcNow().UtcDateTime) == AccountPlanState.ViewOnly
            ? PartnerVaultState.ViewOnly
            : PartnerVaultState.Ready;
    }
}
