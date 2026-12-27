using System.Globalization;
using Bit.Core.Partner.Mail;
using Bit.Core.Platform.Mail.Mailer;
using Bit.Core.Settings;
using Bit.Core.Utilities;

namespace Bit.Core.AccountDeletion.Services;

public interface IAccountDeletionMailService
{
    /// <summary>Warns that a personal account will be deleted because its plan ended a year ago.</summary>
    Task SendIndividualWarningAsync(string email, DateTime deletionDate);

    /// <summary>Warns everyone in a family vault whose plan ended a year ago.</summary>
    Task SendFamilyWarningAsync(IReadOnlyList<string> emails, DateTime deletionDate);

    /// <summary>Warns everyone who still has a work account at a business that has closed.</summary>
    Task SendBusinessWarningAsync(IReadOnlyList<string> emails, string businessName, DateTime deletionDate);
}

public class AccountDeletionMailService(IMailer mailer, IGlobalSettings globalSettings) : IAccountDeletionMailService
{
    private const string _howToExport =
        "To take a copy, sign in to the web vault, choose Tools and then Export vault. Keep the file somewhere safe, " +
        "because anyone who can open it may be able to read your passwords.";

    private const string _forGood = "After that date nobody can get it back, not even JAM IT & Design.";

    public Task SendIndividualWarningAsync(string email, DateTime deletionDate) => SendAsync(
        [email],
        deletionDate,
        "vault",
        [
            "Your JAM Vault plan ended about a year ago. Since then you have been able to see what is in your vault, " +
            "but not change it.",
            $"We will delete your account, and everything in it, on {Show(deletionDate)}.",
            "To keep it, renew your plan before then.",
            _howToExport,
            _forGood,
        ]);

    public Task SendFamilyWarningAsync(IReadOnlyList<string> emails, DateTime deletionDate) => SendAsync(
        emails,
        deletionDate,
        "family vault",
        [
            "The JAM Vault family plan that you are part of ended about a year ago. Since then you have been able to " +
            "see what is in it, but not change it.",
            $"We will delete the family vault, and everything in it, on {Show(deletionDate)}. That includes your own " +
            "account and your own passwords, unless you have another JAM Vault plan.",
            "To keep it, the family's owner has to renew the plan before then.",
            _howToExport,
            _forGood,
        ]);

    public Task SendBusinessWarningAsync(IReadOnlyList<string> emails, string businessName, DateTime deletionDate) =>
        SendAsync(
            emails,
            deletionDate,
            "work vault",
            [
                $"{CoreHelpers.PreventEmailAutoLinking(businessName)} no longer uses JAM Vault.",
                $"We will delete your work account, and the business's shared vaults, on {Show(deletionDate)}.",
                "If you need anything that is in them, ask your employer first, because it may belong to the business.",
                _howToExport,
                _forGood,
            ]);

    private static string Show(DateTime date) => date.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"));

    private async Task SendAsync(
        IReadOnlyList<string> emails, DateTime deletionDate, string what, IReadOnlyList<string> paragraphs)
    {
        var title = $"Your JAM Vault {what} will be deleted on {Show(deletionDate)}";

        // One email each, so that people's addresses are not shown to one another.
        foreach (var email in emails)
        {
            await mailer.SendEmail(new PartnerNoticeMail
            {
                ToEmails = [email],
                Subject = title,
                View = new PartnerNoticeView
                {
                    Title = title,
                    Paragraphs = paragraphs,
                    ButtonText = "Sign in",
                    ButtonUrl = globalSettings.BaseServiceUri.VaultWithHash,
                },
            });
        }
    }
}
