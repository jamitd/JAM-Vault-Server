using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.InviteUsers;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.InviteUsers.Models;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Services;

namespace Bit.Core.Partner.Commands;

public class InvitePartnerFirstOwnerCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IOrganizationRepository organizationRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    ISendOrganizationInvitesCommand sendOrganizationInvitesCommand,
    IEventService eventService) : IInvitePartnerFirstOwnerCommand
{
    public async Task InviteIfReadyAsync(PartnerBusiness business)
    {
        if (business.FirstOwnerEmail is null || business.Status == PartnerBusinessStatus.Closed)
        {
            return;
        }

        var organization = await organizationRepository.GetByIdAsync(business.OrganizationId);
        if (organization is not { Status: OrganizationStatusType.Pending } ||
            !await IsDomainVerifiedAsync(organization.Id, business.FirstOwnerEmail))
        {
            return;
        }

        // An earlier attempt may have stopped after adding the owner and before the email went out.
        var owners = await organizationUserRepository.GetManyByOrganizationAsync(
            organization.Id, OrganizationUserType.Owner);
        var owner = owners.FirstOrDefault();
        if (owner is null)
        {
            owner = OrganizationUser.CreateInvited(
                organization.Id, business.FirstOwnerEmail, OrganizationUserType.Owner);
            owner.ExternalId = business.FirstOwnerStaffId;
            await organizationUserRepository.CreateAsync(owner);
            await eventService.LogOrganizationUserEventAsync(
                owner, EventType.OrganizationUser_Invited, EventSystemUser.PublicApi);
        }

        await sendOrganizationInvitesCommand.SendInvitesAsync(
            new SendInvitesRequest([owner], organization, initOrganization: true));

        business.FirstOwnerEmail = null;
        business.FirstOwnerStaffId = null;
        await partnerBusinessRepository.ReplaceAsync(business);
    }

    private async Task<bool> IsDomainVerifiedAsync(Guid organizationId, string email)
    {
        var domains = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(organizationId);
        return domains.Any(d => d.VerifiedDate.HasValue && PartnerBusiness.IsOnDomain(email, d.DomainName));
    }
}
