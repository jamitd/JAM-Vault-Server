using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Auth.Enums;
using Bit.Core.Auth.Models.Business.Tokenables;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Mail;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Platform.Mail.Mailer;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Settings;
using Bit.Core.Tokens;

namespace Bit.Core.Billing.AccountPlans.Commands;

/// <param name="InvitationId">Null when the person already had an account.</param>
/// <param name="UserId">Null when the person was invited.</param>
public record InviteIndividualResult(Guid? InvitationId, Guid? UserId);

public interface IInviteIndividualCommand
{
    /// <summary>
    /// Emails the person a link to create an account, where they choose their own master password. Someone who
    /// already has an account is given the plan straight away and gets no email.
    /// </summary>
    Task<CommandResult<InviteIndividualResult>> InviteAsync(string email, AccountPlanTerms terms);

    /// <summary>
    /// Sends the invitation again. If the person has created an account in the meantime, they are given the plan.
    /// </summary>
    Task<CommandResult<InviteIndividualResult>> ResendAsync(AccountInvitation invitation);
}

public class InviteIndividualCommand(
    IAccountInvitationRepository invitationRepository,
    IAccountPlanRepository accountPlanRepository,
    IUserRepository userRepository,
    IUserService userService,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    ISetAccountPlanDiscountCommand setDiscountCommand,
    IAcceptAccountInvitationCommand acceptInvitationCommand,
    IDataProtectorTokenFactory<RegistrationEmailVerificationTokenable> tokenFactory,
    IMailer mailer,
    IGlobalSettings globalSettings,
    TimeProvider timeProvider) : IInviteIndividualCommand
{
    public async Task<CommandResult<InviteIndividualResult>> InviteAsync(string email, AccountPlanTerms terms)
    {
        email = email.Trim().ToLowerInvariant();
        if (!SetAccountPlanDiscountCommand.IsValid(terms.Discount))
        {
            return new InvalidDiscount();
        }

        var user = await userRepository.GetByEmailAsync(email);
        if (user is not null)
        {
            return await GivePlanAsync(user.Id, terms);
        }

        if (await invitationRepository.GetByEmailAsync(email) is not null)
        {
            return new AlreadyInvited();
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var invitation = await invitationRepository.CreateAsync(new AccountInvitation
        {
            Email = email,
            ValidUntil = terms.ValidUntil,
            PercentOff = (byte?)terms.Discount?.PercentOff,
            DiscountDuration = terms.Discount?.Duration ?? AccountPlanDiscountDuration.NextPayment,
            DiscountReason = terms.Discount?.Reason.Trim(),
            SentDate = now,
            CreationDate = now,
        });
        await SendAsync(invitation, now);
        return new InviteIndividualResult(invitation.Id, null);
    }

    public async Task<CommandResult<InviteIndividualResult>> ResendAsync(AccountInvitation invitation)
    {
        var user = await userRepository.GetByEmailAsync(invitation.Email);
        if (user is not null)
        {
            await acceptInvitationCommand.AcceptAsync(user);
            return new InviteIndividualResult(null, user.Id);
        }

        invitation.SentDate = timeProvider.GetUtcNow().UtcDateTime;
        await invitationRepository.ReplaceAsync(invitation);
        await SendAsync(invitation, invitation.SentDate);
        return new InviteIndividualResult(invitation.Id, null);
    }

    private async Task<CommandResult<InviteIndividualResult>> GivePlanAsync(Guid userId, AccountPlanTerms terms)
    {
        if (await accountPlanRepository.GetByUserIdAsync(userId) is not null)
        {
            return new AlreadyHasPlan();
        }

        if (await userService.IsClaimedByAnyOrganizationAsync(userId))
        {
            return new WorkAccount();
        }

        var saved = await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            AccountPlanType.Individual, userId, terms.ValidUntil, false));
        if (saved.IsError)
        {
            return saved.AsError;
        }

        await setDiscountCommand.SetAsync(saved.AsSuccess, terms.Discount);
        return new InviteIndividualResult(null, userId);
    }

    private Task SendAsync(AccountInvitation invitation, DateTime now)
    {
        // The link goes to the invited address, so using it proves that the person owns that address.
        var tokenable = new RegistrationEmailVerificationTokenable(
            invitation.Email, null, false, true, RegistrationSource.AccountInvitation)
        {
            ExpirationDate = now.AddDays(AccountInvitation.DaysToAccept),
        };

        return mailer.SendEmail(new AccountInvitationMail
        {
            ToEmails = [invitation.Email],
            View = new AccountInvitationView
            {
                VaultUrl = globalSettings.BaseServiceUri.Vault,
                Email = invitation.Email,
                Token = tokenFactory.Protect(tokenable),
            },
        });
    }
}
