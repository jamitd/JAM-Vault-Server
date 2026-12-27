using Bit.Core.AdminConsole.Enums;
using Bit.Core.AdminConsole.Models.Data.Organizations.Policies;
using Bit.Core.AdminConsole.OrganizationFeatures.Policies;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Queries;

public interface IPartnerContextQuery
{
    Task<PartnerContext> GetAsync(PartnerBusiness business);
}

public class PartnerContextQuery(
    IPartnerMemberRepository partnerMemberRepository,
    IPartnerSharedVaultRepository partnerSharedVaultRepository,
    IPartnerFamilyClaimRepository partnerFamilyClaimRepository,
    IOrganizationRepository organizationRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IPolicyQuery policyQuery) : IPartnerContextQuery
{
    public async Task<PartnerContext> GetAsync(PartnerBusiness business)
    {
        var members = await partnerMemberRepository.GetManyByPartnerBusinessIdAsync(business.Id);
        var familyClaims = (await partnerFamilyClaimRepository.GetManyByPartnerBusinessIdAsync(business.Id))
            .ToDictionary(c => c.PartnerMemberId);
        var organization = await organizationRepository.GetByIdAsync(business.OrganizationId);
        if (organization is null)
        {
            return new PartnerContext
            {
                Business = business,
                Organization = null,
                Members = [.. members],
                OrganizationUsers = [],
                Domains = [],
                SharedVaults = [],
                FamilyClaims = familyClaims,
                ReadyForStudents = false,
            };
        }

        var organizationUsers = await organizationUserRepository.GetManyDetailsByOrganizationAsync(organization.Id);
        var recovery = await policyQuery.RunAsync(organization.Id, PolicyType.ResetPassword);
        return new PartnerContext
        {
            Business = business,
            Organization = organization,
            Members = [.. members],
            OrganizationUsers = organizationUsers.ToDictionary(u => u.Id),
            Domains = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(organization.Id),
            SharedVaults = await partnerSharedVaultRepository.GetManyByOrganizationIdAsync(organization.Id),
            FamilyClaims = familyClaims,
            ReadyForStudents = recovery.Enabled &&
                recovery.Data is not null && recovery.GetDataModel<ResetPasswordDataModel>().AutoEnrollEnabled,
        };
    }
}
