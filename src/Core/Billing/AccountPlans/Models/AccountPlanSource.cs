using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;

namespace Bit.Core.Billing.AccountPlans.Models;

/// <summary>
/// One reason a user has a vault: their own plan, or their membership of an organization.
/// </summary>
public class AccountPlanSource
{
    /// <summary>The organization, or null for the user's own plan.</summary>
    public Guid? OrganizationId { get; set; }

    /// <summary>The plan, or null when the organization does not have one.</summary>
    public Guid? PlanId { get; set; }
    public AccountPlanType? Type { get; set; }
    public DateTime? ValidUntil { get; set; }
    public DateTime? SuspendedDate { get; set; }

    public bool IsViewOnly(DateTime now) =>
        PlanId.HasValue && Type.HasValue &&
        AccountPlan.CalculateState(Type.Value, ValidUntil, SuspendedDate, now) == AccountPlanState.ViewOnly;
}
