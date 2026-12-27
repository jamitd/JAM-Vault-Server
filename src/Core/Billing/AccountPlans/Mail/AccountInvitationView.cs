using System.Net;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Platform.Mail.Mailer;

namespace Bit.Core.Billing.AccountPlans.Mail;

public class AccountInvitationView : BaseMailView
{
    public required string VaultUrl { get; init; }
    public required string Email { get; init; }
    public required string Token { get; init; }

    // The values are in the fragment, as in RegisterVerifyEmail, so that proxies and access logs do not record them.
    public string Url => $"{VaultUrl}/redirect-connector.html#finish-signup" +
        $"?token={WebUtility.UrlEncode(Token)}&email={WebUtility.UrlEncode(Email)}&fromEmail=true";

#pragma warning disable CA1822 // Handlebars reads instance properties only.
    public int DaysToAccept => AccountInvitation.DaysToAccept;
#pragma warning restore CA1822
}

public class AccountInvitationMail : BaseMail<AccountInvitationView>
{
    public override string Subject { get; set; } = "Set up your JAM Vault account";
}
