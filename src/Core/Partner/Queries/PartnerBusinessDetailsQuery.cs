using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Settings;

namespace Bit.Core.Partner.Queries;

public class PartnerBusinessDetailsQuery(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerContextQuery partnerContextQuery,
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
        var context = await partnerContextQuery.GetAsync(business);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var staff = context.CountStaff(now);
        var students = context.CountStudents(now);
        if (context.Organization is null)
        {
            var state = business.ClosedDate?.AddDays(PartnerBusiness.DaysUntilDeletion) <= now
                ? PartnerVaultState.Deleted
                : PartnerVaultState.None;
            return new PartnerBusinessDetails(business, state, staff, students,
                [.. business.GetEmailDomains().Select(name => new PartnerDomain(name, false, null))], null, null, null);
        }

        return new PartnerBusinessDetails(
            business,
            await GetVaultStateAsync(business, context.Organization),
            staff,
            students,
            [.. context.Domains
                .OrderBy(d => d.DomainName, StringComparer.Ordinal)
                .Select(d => new PartnerDomain(d.DomainName, d.VerifiedDate.HasValue, d.Txt))],
            context.HasOwners ? PartnerMailService.GetMembersUrl(globalSettings, business) : null,
            context.HasOwners ? PartnerMailService.GetApprovalsUrl(globalSettings, business) : null,
            context.Domains.Any(d => d.VerifiedDate is null)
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
