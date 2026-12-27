using System.Globalization;
using Bit.Core.Auth.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Entities;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Mail;
using Bit.Core.Partner.Models;
using Bit.Core.Platform.Mail.Mailer;
using Bit.Core.Settings;
using Bit.Core.Tokens;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Services;

public interface IPartnerMailService
{
    /// <summary>Tells the old address that an invitation which was not accepted now goes to another address.</summary>
    Task SendInvitationMovedAsync(string previousEmail, string businessName);

    /// <summary>Asks the current address to agree to the member's new one.</summary>
    /// <param name="askedByPortal">False when the person asked for the change themselves in JAM Vault.</param>
    Task SendConfirmNewEmailAsync(PartnerMember member, string businessName, bool askedByPortal = true);

    /// <param name="requests">One sentence for each request.</param>
    Task SendApprovalNeededAsync(
        IReadOnlyList<string> ownerEmails, PartnerBusiness business, IReadOnlyList<string> requests);

    Task SendApprovedAsync(IReadOnlyList<string> ownerEmails, PartnerBusiness business, string approvedBy,
        IReadOnlyList<string> requests);

    Task SendStatusChangedAsync(IReadOnlyList<string> ownerEmails, PartnerBusiness business);

    /// <summary>Tells a student when their account will be locked, and how to save their own passwords first.</summary>
    Task SendStudentLeavingAsync(PartnerMember member, string schoolName);

    /// <summary>Emails the work address a link to claim a family vault with.</summary>
    Task SendFamilyInvitationAsync(
        PartnerMember member, PartnerFamilyClaim claim, string businessName, PartnerFamilyOffer offer);

    Task SendFamilyAlreadyClaimedAsync(PartnerMember member, string businessName);

    /// <summary>Emails a personal address a link to use the offer for the family vault that it already owns.</summary>
    Task SendUseFamilyOfferAsync(
        User user, PartnerFamilyClaim claim, Guid familyId, string businessName, PartnerFamilyOffer offer);

    /// <summary>
    /// Tells the owners of a family vault that the offer has started, changed or ended. It does not name the business.
    /// </summary>
    /// <param name="ownerEmails">Personal addresses.</param>
    /// <param name="validUntil">The end of the time that is free or paid for, or null when it is free.</param>
    /// <param name="seats">How many people the family vault is for, which decides the price.</param>
    /// <param name="paid">Whether some of the time until then was paid for.</param>
    Task SendFamilyTermsChangedAsync(
        IReadOnlyList<string> ownerEmails, PartnerFamilyOffer offer, DateTime? validUntil, int? seats, bool paid);
}

public class PartnerMailService(
    IMailer mailer,
    IDataProtectorTokenFactory<PartnerEmailChangeTokenable> tokenFactory,
    IDataProtectorTokenFactory<PartnerFamilyTokenable> familyTokenFactory,
    IGlobalSettings globalSettings,
    TimeProvider timeProvider) : IPartnerMailService
{
    private const int _maxRequestsListed = 20;

    private const string _notExpected =
        "If you did not expect this, sign in and check who is on your members page, then contact JAM IT & Design.";

    public Task SendInvitationMovedAsync(string previousEmail, string businessName) => SendAsync(
        [previousEmail],
        "Your JAM Vault invitation has moved",
        [
            $"{Show(businessName)} has changed the work email address for your JAM Vault invitation.",
            "The link we sent you here no longer works. A new invitation has gone to the new address.",
            "If you did not expect this, tell your employer.",
        ]);

    public Task SendConfirmNewEmailAsync(PartnerMember member, string businessName, bool askedByPortal = true)
    {
        var token = tokenFactory.Protect(new PartnerEmailChangeTokenable(member, timeProvider.GetUtcNow().UtcDateTime));
        return SendAsync(
            [member.Email],
            "Confirm your new work email for JAM Vault",
            [
                askedByPortal
                    ? $"{Show(businessName)} has asked to change the email address you sign in to JAM Vault with."
                    : "Someone signed in as you has asked to change the email address you sign in to JAM Vault with.",
                $"New address: {member.NewEmail}",
                "Nothing changes unless you agree. Carry on signing in with this address until then.",
                askedByPortal
                    ? "If you did not expect this, refuse the change and tell your employer."
                    : "If this was not you, refuse the change, then change your master password and tell your employer.",
                $"This link works for {PartnerEmailChangeTokenable.DaysToAnswer} days.",
            ],
            "Agree or refuse",
            $"{globalSettings.BaseServiceUri.VaultWithHash}/work-email-change?token={Uri.EscapeDataString(token)}");
    }

    public Task SendApprovalNeededAsync(
        IReadOnlyList<string> ownerEmails, PartnerBusiness business, IReadOnlyList<string> requests) => SendAsync(
        ownerEmails,
        "Your approval is needed in JAM Vault",
        [
            $"The customer portal has asked for changes at {Show(business.Name)} that wait for an owner:",
            .. Shorten(requests),
            "Nothing happens until an owner agrees with a two-step code. " +
            $"A request that nobody answers in {PartnerApproval.DaysToAnswer} days is dropped.",
            _notExpected,
        ],
        "See the requests",
        GetApprovalsUrl(globalSettings, business));

    public Task SendApprovedAsync(IReadOnlyList<string> ownerEmails, PartnerBusiness business, string approvedBy,
        IReadOnlyList<string> requests) => SendAsync(
        ownerEmails,
        "Changes were approved in JAM Vault",
        [$"{Show(approvedBy)} approved these changes at {Show(business.Name)}:", .. Shorten(requests), _notExpected],
        "See your members",
        GetMembersUrl(globalSettings, business));

    public Task SendStatusChangedAsync(IReadOnlyList<string> ownerEmails, PartnerBusiness business)
    {
        var suspended = business.Status == PartnerBusinessStatus.Suspended;
        return SendAsync(
            ownerEmails,
            suspended ? "Your JAM Vault is now view only" : "Your JAM Vault is active",
            [
                suspended
                    ? $"The customer portal has suspended {Show(business.Name)}. Everyone can still view, copy and export, " +
                      "but nobody can add or change anything. Nothing has been deleted."
                    : $"The customer portal has made {Show(business.Name)} active. Everyone can use it as normal.",
                _notExpected,
            ],
            "See your members",
            GetMembersUrl(globalSettings, business));
    }

    public Task SendStudentLeavingAsync(PartnerMember member, string schoolName)
    {
        var date = member.LeavesAt!.Value.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"));
        return SendAsync(
            [member.Email],
            $"Your school JAM Vault closes on {date}",
            [
                $"You are leaving {Show(schoolName)}, so your JAM Vault account there will be locked on {date}. " +
                $"It will be deleted {AccountLock.DaysUntilDeletion} days later.",
                "Before then, save any passwords of your own somewhere else. You can copy them one at a time, or sign in to " +
                "the web vault, choose Tools and then Export vault. Keep that file private, because anyone who can open " +
                "it may be able to read your passwords.",
                "If an account of yours uses your school email address, change it to another address while you can still " +
                "read your school email.",
                "If you think this is a mistake, or you need help, ask your school.",
            ],
            "Sign in",
            globalSettings.BaseServiceUri.VaultWithHash);
    }

    public Task SendFamilyInvitationAsync(
        PartnerMember member, PartnerFamilyClaim claim, string businessName, PartnerFamilyOffer offer) => SendAsync(
        [member.Email],
        "Claim your family vault",
        [
            $"{Show(businessName)} gives you a JAM Vault family vault {Describe(offer)}. It is for you and up to " +
            $"{AccountPlanPrices.FamilyMembersIncluded - 1} other people, to keep your own passwords in.",
            "It is separate from your work vault. You will use your own personal email address for it.",
            "Your employer can see that you have claimed a family vault, but never your personal email address or " +
            "anything you keep in it.",
            $"This link is only for you. It works once, for {PartnerFamilyTokenable.DaysToClaim} days.",
        ],
        "Claim your family vault",
        GetFamilyUrl("family-vault-claim", new PartnerFamilyTokenable(claim)));

    public Task SendFamilyAlreadyClaimedAsync(PartnerMember member, string businessName) => SendAsync(
        [member.Email],
        "You have already claimed your family vault",
        [
            $"Someone asked for a new link to claim the family vault that comes with your job at {Show(businessName)}.",
            "You already have one, so there is nothing to do. Sign in to JAM Vault with the personal email address you " +
            "chose.",
        ]);

    public Task SendUseFamilyOfferAsync(
        User user, PartnerFamilyClaim claim, Guid familyId, string businessName, PartnerFamilyOffer offer)
    {
        var token = new PartnerFamilyTokenable(claim) { FamilyId = familyId, OwnerId = user.Id };
        return SendAsync(
            [user.Email],
            "Use your work offer for your family vault",
            [
                $"{Show(businessName)} gives its staff a family vault {Describe(offer)}. Someone who works there asked " +
                "to use that for the family vault you already have.",
                "Nothing you keep in it changes, and your employer cannot see it or this email address.",
                "If you did not ask for this, you can ignore this email.",
            ],
            "Use the offer",
            GetFamilyUrl("family-vault-offer", token));
    }

    public Task SendFamilyTermsChangedAsync(IReadOnlyList<string> ownerEmails, PartnerFamilyOffer offer,
        DateTime? validUntil, int? seats, bool paid)
    {
        if (offer == PartnerFamilyOffer.Free)
        {
            return SendAsync(ownerEmails, "Your family vault is free",
            [
                "Your JAM Vault family vault is now free, because of your job. You do not need to do anything.",
            ]);
        }

        var ended = offer == PartnerFamilyOffer.None;
        var percentOff = PartnerFamilyTerms.GetPercentOff(offer);
        var price = AccountPlanPrices.GetYearly(AccountPlanType.Family, seats, percentOff)!.Value
            .ToString("0.00", CultureInfo.InvariantCulture);
        var end = validUntil!.Value.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"));
        return SendAsync(ownerEmails,
            ended ? "Your family vault is yours to keep" : "Your family vault offer has changed",
            [
                ended
                    ? "Your JAM Vault family vault no longer comes with your job. It is still yours, and nothing in it " +
                      "changes."
                    : "Your JAM Vault family vault is now half price, because of your job.",
                (ended, paid) switch
                {
                    (true, true) => $"We have added {PartnerFamilyClaim.FreeDaysAfterOffer} free days to the time you " +
                        $"paid for, so it now runs until {end}.",
                    (false, true) => $"You have paid until {end}.",
                    _ => $"It is free until {end}.",
                },
                $"After that it costs £{price} a year if you want to carry on, which is {percentOff}% off. You will not " +
                "be charged unless you choose to continue.",
                "If you do not continue, you can still see, copy and export what is in it, but not add or change anything.",
            ]);
    }

    private static string Describe(PartnerFamilyOffer offer) =>
        offer == PartnerFamilyOffer.Free ? "for free" : "at half price";

    private string GetFamilyUrl(string page, PartnerFamilyTokenable token) =>
        $"{globalSettings.BaseServiceUri.VaultWithHash}/{page}?token={Uri.EscapeDataString(familyTokenFactory.Protect(token))}";

    public static string GetMembersUrl(IGlobalSettings globalSettings, PartnerBusiness business) =>
        $"{globalSettings.BaseServiceUri.VaultWithHash}/organizations/{business.OrganizationId}/members";

    public static string GetApprovalsUrl(IGlobalSettings globalSettings, PartnerBusiness business) =>
        $"{globalSettings.BaseServiceUri.VaultWithHash}/organizations/{business.OrganizationId}/portal-approvals";

    /// <summary>Names come from the portal, so an email app must not turn them into links.</summary>
    private static string Show(string name) => CoreHelpers.PreventEmailAutoLinking(name);

    private static IEnumerable<string> Shorten(IReadOnlyList<string> requests) => requests.Count <= _maxRequestsListed
        ? requests
        : [.. requests.Take(_maxRequestsListed), $"And {requests.Count - _maxRequestsListed} more."];

    private async Task SendAsync(IReadOnlyList<string> to, string title, IReadOnlyList<string> paragraphs,
        string? buttonText = null, string? buttonUrl = null)
    {
        // One email each, so that owners' addresses are not shown to one another.
        foreach (var email in to)
        {
            await mailer.SendEmail(new PartnerNoticeMail
            {
                ToEmails = [email],
                Subject = title,
                View = new PartnerNoticeView
                {
                    Title = title,
                    Paragraphs = paragraphs,
                    ButtonText = buttonText,
                    ButtonUrl = buttonUrl,
                },
            });
        }
    }
}
