using Bit.Core.Partner.Entities;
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
}

public class PartnerMailService(
    IMailer mailer,
    IDataProtectorTokenFactory<PartnerEmailChangeTokenable> tokenFactory,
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
        var suspended = business.Status == Enums.PartnerBusinessStatus.Suspended;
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
