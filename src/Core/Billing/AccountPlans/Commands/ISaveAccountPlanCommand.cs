using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;

namespace Bit.Core.Billing.AccountPlans.Commands;

/// <param name="HolderId">
/// The user for <see cref="AccountPlanType.Individual"/>, otherwise the organization.
/// </param>
public record SaveAccountPlanRequest(AccountPlanType Type, Guid HolderId, DateTime? ValidUntil, bool Suspended);

public record AccountPlanHolderNotFound() : NotFoundError("The account for this plan was not found.");

public interface ISaveAccountPlanCommand
{
    /// <summary>
    /// Creates the holder's plan, or changes the one it already has.
    /// </summary>
    Task<CommandResult<AccountPlan>> SaveAsync(SaveAccountPlanRequest request);
}
