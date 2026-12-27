using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations.Interfaces;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;
using Bit.Core.Tokens;

namespace Bit.Core.Partner.Commands;

/// <param name="EmailSent">Whether an email has already gone to a personal address.</param>
public record PartnerFamilyInvitation(string BusinessName, PartnerFamilyOffer Offer, bool EmailSent);

/// <summary>
/// Does what the links to claim a family vault are for.
/// </summary>
public interface IClaimPartnerFamilyCommand
{
    /// <summary>What a link is about. It changes nothing, because email scanners open links too.</summary>
    Task<CommandResult<PartnerFamilyInvitation>> GetAsync(string token);

    /// <summary>
    /// Emails the personal address a way to set up a new family vault or, if the address already owns one, to use the
    /// offer for it. The answer does not say which, because whoever has the link may not own the address.
    /// </summary>
    Task<CommandResult<PartnerFamilyInvitation>> StartAsync(string token, string personalEmail);

    /// <summary>Uses the offer for the family vault that the link in the personal email names.</summary>
    Task<CommandResult<PartnerFamilyInvitation>> UseExistingAsync(string token);
}

public class ClaimPartnerFamilyCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository,
    IPartnerFamilyClaimRepository partnerFamilyClaimRepository,
    IPartnerContextQuery partnerContextQuery,
    IOrganizationRepository organizationRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IOrganizationDeleteCommand organizationDeleteCommand,
    IUserRepository userRepository,
    IAccountPlanRepository accountPlanRepository,
    IInviteFamilyCommand inviteFamilyCommand,
    IPartnerMailService partnerMailService,
    IDataProtectorTokenFactory<PartnerFamilyTokenable> tokenFactory,
    PartnerBusinessLock partnerBusinessLock,
    TimeProvider timeProvider) : IClaimPartnerFamilyCommand
{
    public const int PersonalEmailsPerInvitation = 5;
    private const string _familyName = "My family";

    public Task<CommandResult<PartnerFamilyInvitation>> GetAsync(string token) =>
        OpenAsync(token, (link, _) => Task.FromResult<CommandResult<PartnerFamilyInvitation>>(link.Describe()));

    public Task<CommandResult<PartnerFamilyInvitation>> StartAsync(string token, string personalEmail) =>
        OpenAsync(token, async (link, now) =>
        {
            var claim = link.Claim;
            personalEmail = personalEmail.Trim().ToLowerInvariant();
            if (await IsWorkEmailAsync(link, personalEmail))
            {
                return new PartnerFamilyWorkEmail();
            }

            if (link.Offer == PartnerFamilyOffer.HalfPrice)
            {
                return new PartnerFamilyPaymentNotReady();
            }

            if (claim.PersonalEmailsSent >= PersonalEmailsPerInvitation)
            {
                return new PartnerFamilyTooManyEmails();
            }

            await RemoveUnfinishedAsync(link);
            claim.OrganizationId = null;
            claim.PersonalEmailsSent++;
            claim.RevisionDate = now;
            await partnerFamilyClaimRepository.ReplaceAsync(claim);

            var user = await userRepository.GetByEmailAsync(personalEmail);
            var familyId = user is null ? null : await FindFamilyAsync(user);
            if (familyId is not null)
            {
                await partnerMailService.SendUseFamilyOfferAsync(
                    user!, claim, familyId.Value, link.BusinessName, link.Offer);
                return link.Describe();
            }

            // The email that this sends proves that the address is theirs, because nobody else can open its link.
            var invited = await inviteFamilyCommand.InviteAsync(_familyName, personalEmail,
                AccountPlanPrices.FamilyMembersIncluded, PartnerFamilyTerms.Get(claim, link.Offer, now));
            if (invited.IsError)
            {
                return invited.AsError is WorkAccount
                    ? new PartnerFamilyWorkEmail()
                    : throw new InvalidOperationException(
                        $"Setting aside a family vault failed: {invited.AsError.GetType().Name}.");
            }

            claim.OrganizationId = invited.AsSuccess.Id;
            claim.Offer = link.Offer;
            await partnerFamilyClaimRepository.ReplaceAsync(claim);
            return link.Describe();
        }, forWorkAddress: true);

    public Task<CommandResult<PartnerFamilyInvitation>> UseExistingAsync(string token) =>
        OpenAsync(token, async (link, now) =>
        {
            var familyId = link.Token.FamilyId!.Value;
            var plan = await accountPlanRepository.GetByOrganizationIdAsync(familyId);
            if (!await IsOwnerAsync(familyId, link.Token.OwnerId) || plan is not { Type: AccountPlanType.Family })
            {
                return new PartnerLinkExpired();
            }

            if (link.Offer == PartnerFamilyOffer.HalfPrice)
            {
                return new PartnerFamilyPaymentNotReady();
            }

            // It may still be linked to an offer that has ended, from this or another business.
            var earlier = await partnerFamilyClaimRepository.GetByOrganizationIdAsync(familyId);
            if (earlier is null ? plan.ValidUntil is null : earlier.EndedDate is null)
            {
                return new PartnerFamilyCannotUse();
            }

            var claim = link.Claim;
            await RemoveUnfinishedAsync(link);
            if (earlier is not null)
            {
                await partnerFamilyClaimRepository.DeleteAsync(earlier);
            }

            var paidUntil = earlier is null ? plan.ValidUntil : earlier.PaidUntil;
            claim.OrganizationId = familyId;
            claim.PaidUntil = paidUntil > now ? paidUntil : null;
            claim.ClaimedDate = now;
            claim.InvitationCode = null;
            claim.RevisionDate = now;

            // The background job sees that the vault does not have the offer's terms yet, and gives it them.
            claim.Offer = PartnerFamilyOffer.None;
            await partnerFamilyClaimRepository.ReplaceAsync(claim);
            return link.Describe();
        }, forWorkAddress: false);

    /// <param name="forWorkAddress">Which of the two links it has to be, or null for either.</param>
    private async Task<CommandResult<PartnerFamilyInvitation>> OpenAsync(string token,
        Func<Link, DateTime, Task<CommandResult<PartnerFamilyInvitation>>> useAsync, bool? forWorkAddress = null)
    {
        if (!tokenFactory.TryUnprotect(token, out var tokenable) || !tokenable.Valid ||
            forWorkAddress == tokenable.FamilyId.HasValue)
        {
            return new PartnerLinkExpired();
        }

        var claim = await partnerFamilyClaimRepository.GetByIdAsync(tokenable.ClaimId);
        var member = claim is null ? null : await partnerMemberRepository.GetByIdAsync(claim.PartnerMemberId);
        var business = member is null ? null : await partnerBusinessRepository.GetByIdAsync(member.PartnerBusinessId);
        if (business is null)
        {
            return new PartnerLinkExpired();
        }

        using var _ = await partnerBusinessLock.AcquireAsync(business.ExternalId);
        business = (await partnerBusinessRepository.GetByExternalIdAsync(business.ExternalId))!;
        var context = await partnerContextQuery.GetAsync(business);
        claim = context.FamilyClaims.GetValueOrDefault(member!.Id);
        member = context.Members.FirstOrDefault(m => m.Id == member.Id);
        if (claim is null || member is null || claim.InvitationCode != tokenable.InvitationCode)
        {
            return new PartnerLinkExpired();
        }

        // Once its owner has set up the vault it is claimed, although the background job may not have noticed yet.
        var family = claim.OrganizationId is { } id ? await organizationRepository.GetByIdAsync(id) : null;
        if (family is { Status: OrganizationStatusType.Created })
        {
            return new PartnerLinkExpired();
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var offer = context.GetFamilyOffer(member, now);
        return offer == PartnerFamilyOffer.None
            ? new PartnerNotEligible()
            : await useAsync(new Link(tokenable, claim, context, offer, family), now);
    }

    private async Task<bool> IsWorkEmailAsync(Link link, string email) =>
        link.Context.Business.GetEmailDomains().Any(d => PartnerBusiness.IsOnDomain(email, d)) ||
        (await organizationDomainRepository.GetClaimedDomainsByDomainNameAsync(email[(email.LastIndexOf('@') + 1)..]))
            .Count > 0;

    /// <summary>
    /// Removes a family vault that was set aside for this claim and that nobody has set up, so it holds nothing.
    /// </summary>
    private Task RemoveUnfinishedAsync(Link link) =>
        link.Unfinished is null ? Task.CompletedTask : organizationDeleteCommand.DeleteAsync(link.Unfinished);

    private async Task<Guid?> FindFamilyAsync(User user)
    {
        foreach (var membership in await organizationUserRepository.GetManyByUserAsync(user.Id))
        {
            if (IsOwner(membership) && await accountPlanRepository.GetByOrganizationIdAsync(membership.OrganizationId)
                is { Type: AccountPlanType.Family })
            {
                return membership.OrganizationId;
            }
        }

        return null;
    }

    private async Task<bool> IsOwnerAsync(Guid familyId, Guid? userId) => userId is { } id &&
        await organizationUserRepository.GetByOrganizationAsync(familyId, id) is { } membership && IsOwner(membership);

    private static bool IsOwner(OrganizationUser membership) => membership is
    { Type: OrganizationUserType.Owner, Status: OrganizationUserStatusType.Confirmed };

    private sealed record Link(
        PartnerFamilyTokenable Token, PartnerFamilyClaim Claim, PartnerContext Context, PartnerFamilyOffer Offer,
        Organization? Unfinished)
    {
        public string BusinessName => Context.Business.Name;

        public PartnerFamilyInvitation Describe() => new(BusinessName, Offer, Claim.PersonalEmailsSent > 0);
    }
}
