using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using OneOf.Types;

namespace Bit.Core.Partner.Commands;

public interface IInvitePartnerFamilyCommand
{
    /// <summary>
    /// Emails the person's work address a private link to claim a family vault with. It replaces the last link.
    /// </summary>
    Task<CommandResult> InviteAsync(string businessExternalId, string memberExternalId);
}

public class InvitePartnerFamilyCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerFamilyClaimRepository partnerFamilyClaimRepository,
    IPartnerContextQuery partnerContextQuery,
    IPartnerMailService partnerMailService,
    PartnerBusinessLock partnerBusinessLock,
    TimeProvider timeProvider) : IInvitePartnerFamilyCommand
{
    public const int InvitationsPerDay = 3;

    public async Task<CommandResult> InviteAsync(string businessExternalId, string memberExternalId)
    {
        using var _ = await partnerBusinessLock.AcquireAsync(businessExternalId);

        var business = await partnerBusinessRepository.GetByExternalIdAsync(businessExternalId);
        if (business is null || business.Revision == 0)
        {
            return new PartnerNotFound();
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var context = await partnerContextQuery.GetAsync(business);
        var member = context.Members.FirstOrDefault(m => m.ExternalId == memberExternalId);
        if (member is null || member.Revision == 0)
        {
            return new PartnerNotFound();
        }

        var offer = context.GetFamilyOffer(member, now);
        if (offer == PartnerFamilyOffer.None)
        {
            return new PartnerNotEligible();
        }

        var claim = context.FamilyClaims.GetValueOrDefault(member.Id) ??
            new PartnerFamilyClaim { PartnerMemberId = member.Id, CreationDate = now };
        var sentToday = claim.InvitationDate?.Date == now.Date ? claim.InvitationsSent : 0;
        if (sentToday >= InvitationsPerDay)
        {
            return new PartnerTooManyInvitations();
        }

        claim.InvitationDate = now;
        claim.InvitationsSent = sentToday + 1;
        claim.InvitationCode = claim.ClaimedDate is null ? Guid.NewGuid() : null;
        claim.PersonalEmailsSent = 0;
        claim.RevisionDate = now;
        await partnerFamilyClaimRepository.UpsertAsync(claim);

        // The portal gets the same answer either way. Only the person's own work address is told which it was.
        if (claim.ClaimedDate is null)
        {
            await partnerMailService.SendFamilyInvitationAsync(member, claim, business.Name, offer);
        }
        else
        {
            await partnerMailService.SendFamilyAlreadyClaimedAsync(member, business.Name);
        }

        return new None();
    }
}
