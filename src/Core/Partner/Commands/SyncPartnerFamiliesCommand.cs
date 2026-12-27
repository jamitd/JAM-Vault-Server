using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations.Interfaces;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;
using Microsoft.Extensions.Logging;

namespace Bit.Core.Partner.Commands;

public interface ISyncPartnerFamiliesCommand
{
    /// <summary>
    /// Keeps the business's family claims up to date: notices new family vaults, gives them other terms when the offer
    /// changes or ends, and forgets which vault belongs to whom when it no longer matters.
    /// </summary>
    Task SyncAsync(PartnerContext context);
}

public class SyncPartnerFamiliesCommand(
    IPartnerFamilyClaimRepository partnerFamilyClaimRepository,
    IOrganizationRepository organizationRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDeleteCommand organizationDeleteCommand,
    ISetPartnerFamilyTermsCommand setTermsCommand,
    IPartnerMailService partnerMailService,
    TimeProvider timeProvider,
    ILogger<SyncPartnerFamiliesCommand> logger) : ISyncPartnerFamiliesCommand
{
    /// <summary>After this, neither the link nor the email that it sent on its last day works any more.</summary>
    private const int _daysToFinish = PartnerFamilyTokenable.DaysToClaim + 7;

    public async Task SyncAsync(PartnerContext context)
    {
        var claims = context.FamilyClaims.Values.ToList();
        if (claims.Count == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var families = (await organizationRepository.GetManyByIdsAsync(claims.Select(c => c.OrganizationId).OfType<Guid>()))
            .ToDictionary(o => o.Id);
        foreach (var claim in claims)
        {
            try
            {
                var family = claim.OrganizationId is { } id ? families.GetValueOrDefault(id) : null;
                await SyncAsync(context, claim, family, now);
            }
            catch (Exception exception)
            {
                // One vault must not hold up the others, and it is tried again the next time.
                logger.LogError(exception, "Updating family claim {ClaimId} failed.", claim.Id);
            }
        }
    }

    private async Task SyncAsync(PartnerContext context, PartnerFamilyClaim claim, Organization? family, DateTime now)
    {
        var offer = context.GetFamilyOffer(context.Members.Single(m => m.Id == claim.PartnerMemberId), now);
        if (claim.ClaimedDate is not null && family is null)
        {
            // The person has deleted their family vault, so the offer can be claimed again.
            await ForgetAsync(context, claim);
            return;
        }

        if (claim.ClaimedDate is null)
        {
            if (family is not { Status: OrganizationStatusType.Created })
            {
                await DropUnfinishedAsync(context, claim, family, offer, now);
                return;
            }

            claim.ClaimedDate = now;
            claim.InvitationCode = null;
            claim.RevisionDate = now;
            await partnerFamilyClaimRepository.ReplaceAsync(claim);
        }

        if (claim.Offer != offer)
        {
            var terms = await setTermsCommand.SetAsync(claim, offer, now);

            // Saved last, so that a failure sends the email twice instead of not at all.
            await partnerMailService.SendFamilyTermsChangedAsync(
                await GetOwnerEmailsAsync(family!), offer, terms.ValidUntil, family!.Seats, claim.PaidUntil > now);
            await partnerFamilyClaimRepository.ReplaceAsync(claim);
        }
        else if (claim.EndedDate?.AddDays(PartnerFamilyClaim.FreeDaysAfterOffer) <= now)
        {
            await ForgetAsync(context, claim);
        }
    }

    private async Task DropUnfinishedAsync(PartnerContext context, PartnerFamilyClaim claim, Organization? family,
        PartnerFamilyOffer offer, DateTime now)
    {
        if (offer != PartnerFamilyOffer.None && claim.InvitationDate?.AddDays(_daysToFinish) > now)
        {
            return;
        }

        if (family is not null)
        {
            await organizationDeleteCommand.DeleteAsync(family);
        }

        await ForgetAsync(context, claim);
    }

    private async Task ForgetAsync(PartnerContext context, PartnerFamilyClaim claim)
    {
        await partnerFamilyClaimRepository.DeleteAsync(claim);
        context.FamilyClaims.Remove(claim.PartnerMemberId);
    }

    private async Task<IReadOnlyList<string>> GetOwnerEmailsAsync(Organization family) =>
        [.. (await organizationUserRepository.GetManyDetailsByOrganizationAsync(family.Id))
            .Where(u => u is { Type: OrganizationUserType.Owner, Status: OrganizationUserStatusType.Confirmed })
            .Select(u => u.Email)];
}
