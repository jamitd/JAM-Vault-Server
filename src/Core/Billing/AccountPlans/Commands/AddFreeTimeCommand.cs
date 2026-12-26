using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Entities;

namespace Bit.Core.Billing.AccountPlans.Commands;

/// <summary>
/// The only way to give free time, so that payments can be kept in step from one place.
/// </summary>
public interface IAddFreeTimeCommand
{
    /// <summary>
    /// Moves the end of a plan. Time is added to today when the plan has already ended.
    /// </summary>
    Task<CommandResult<AccountPlan>> AddAsync(AccountPlan plan, int days);
}

public class AddFreeTimeCommand(
    ISaveAccountPlanCommand saveAccountPlanCommand,
    TimeProvider timeProvider) : IAddFreeTimeCommand
{
    private const int _maximumDays = 730;

    public async Task<CommandResult<AccountPlan>> AddAsync(AccountPlan plan, int days)
    {
        if (days is < 1 or > _maximumDays)
        {
            return new InvalidFreeTime();
        }

        if (plan.ValidUntil is null)
        {
            return new PlanHasNoEndDate();
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var start = plan.ValidUntil > now ? plan.ValidUntil.Value : now;
        return await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            plan.Type, plan.OrganizationId ?? plan.UserId!.Value, start.AddDays(days), plan.SuspendedDate.HasValue));
    }
}
