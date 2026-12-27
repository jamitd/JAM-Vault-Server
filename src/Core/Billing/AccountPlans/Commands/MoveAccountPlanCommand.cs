using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Repositories;

namespace Bit.Core.Billing.AccountPlans.Commands;

/// <summary>
/// Moves a customer between an individual and a family plan. The old plan runs on for a while, so that the
/// customer has time to accept the new one and to copy shared passwords.
/// </summary>
public interface IMoveAccountPlanCommand
{
    /// <returns>The new family, whose owner is invited by email.</returns>
    Task<CommandResult<Organization>> ToFamilyAsync(User user, AccountPlan plan, string familyName, int members);

    /// <returns>The ID of the family's owner, who now has an individual plan.</returns>
    Task<CommandResult<Guid>> ToIndividualAsync(Organization family, AccountPlan plan);
}

public class MoveAccountPlanCommand(
    IAccountPlanDiscountRepository discountRepository,
    IOrganizationUserRepository organizationUserRepository,
    IUserRepository userRepository,
    IInviteFamilyCommand inviteFamilyCommand,
    IInviteIndividualCommand inviteIndividualCommand,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    TimeProvider timeProvider) : IMoveAccountPlanCommand
{
    public const int DaysOldPlanStays = 30;

    public async Task<CommandResult<Organization>> ToFamilyAsync(
        User user, AccountPlan plan, string familyName, int members)
    {
        var invited = await inviteFamilyCommand.InviteAsync(
            familyName, user.Email, members, await GetTermsAsync(plan));
        if (invited.IsSuccess)
        {
            await EndSoonAsync(plan, user.Id);
        }

        return invited;
    }

    public async Task<CommandResult<Guid>> ToIndividualAsync(Organization family, AccountPlan plan)
    {
        var owners = (await organizationUserRepository.GetManyByOrganizationAsync(
                family.Id, OrganizationUserType.Owner))
            .Where(o => o.Status == OrganizationUserStatusType.Confirmed && o.UserId.HasValue)
            .ToList();
        var owner = owners.Count == 1 ? await userRepository.GetByIdAsync(owners[0].UserId!.Value) : null;
        if (owner is null)
        {
            return new NoSingleOwner();
        }

        var given = await inviteIndividualCommand.InviteAsync(owner.Email, await GetTermsAsync(plan));
        if (given.IsError)
        {
            return given.AsError;
        }

        await EndSoonAsync(plan, family.Id);
        return owner.Id;
    }

    private async Task<AccountPlanTerms> GetTermsAsync(AccountPlan plan)
    {
        var discount = await discountRepository.GetByAccountPlanIdAsync(plan.Id);
        return new AccountPlanTerms(plan.ValidUntil, discount is null
            ? null
            : new AccountPlanDiscountTerms(discount.PercentOff, discount.Duration, discount.Source, discount.Reason));
    }

    private async Task EndSoonAsync(AccountPlan plan, Guid holderId)
    {
        var end = timeProvider.GetUtcNow().UtcDateTime.Date.AddDays(DaysOldPlanStays);
        if (plan.ValidUntil is null || plan.ValidUntil > end)
        {
            await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
                plan.Type, holderId, end, plan.SuspendedDate.HasValue));
        }
    }
}
