using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;

namespace Bit.Core.Billing.AccountPlans.Commands;

public interface IAcceptAccountInvitationCommand
{
    /// <summary>
    /// Gives the user the plan that is waiting for their email address, if there is one. Call it only when the
    /// user is known to own the address.
    /// </summary>
    Task AcceptAsync(User user);
}

public class AcceptAccountInvitationCommand(
    IAccountInvitationRepository invitationRepository,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    ISetAccountPlanDiscountCommand setDiscountCommand) : IAcceptAccountInvitationCommand
{
    public async Task AcceptAsync(User user)
    {
        var invitation = await invitationRepository.GetByEmailAsync(user.Email.ToLowerInvariant());
        if (invitation is null)
        {
            return;
        }

        var saved = await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            AccountPlanType.Individual, user.Id, invitation.ValidUntil, false));
        if (saved.IsError)
        {
            return;
        }

        if (invitation.PercentOff.HasValue)
        {
            await setDiscountCommand.SetAsync(saved.AsSuccess, new AccountPlanDiscountTerms(
                invitation.PercentOff.Value, invitation.DiscountDuration, AccountPlanDiscountSource.Admin,
                invitation.DiscountReason ?? string.Empty));
        }

        // Deleted last, so that an invitation is never lost before its plan exists.
        await invitationRepository.DeleteAsync(invitation);
    }
}
