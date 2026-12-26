using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Billing.AccountPlans.Entities;

/// <summary>
/// What an organization or a person is entitled to. Exactly one of <see cref="OrganizationId"/> and
/// <see cref="UserId"/> is set. An account without a plan is not restricted by one.
/// </summary>
public class AccountPlan : ITableObject<Guid>
{
    public const int GraceDays = 14;

    public Guid Id { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? UserId { get; set; }
    public AccountPlanType Type { get; set; }

    /// <summary>
    /// The end of the paid period, or null when the plan runs until it is suspended.
    /// </summary>
    public DateTime? ValidUntil { get; set; }
    public DateTime? SuspendedDate { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }

    public AccountPlanState GetState(DateTime now) => CalculateState(Type, ValidUntil, SuspendedDate, now);

    public static AccountPlanState CalculateState(
        AccountPlanType type, DateTime? validUntil, DateTime? suspendedDate, DateTime now)
    {
        if (suspendedDate.HasValue)
        {
            return AccountPlanState.ViewOnly;
        }

        if (validUntil is null || now < validUntil)
        {
            return AccountPlanState.Active;
        }

        // A business gets its grace period from whoever bills it, before the plan is allowed to end.
        return type != AccountPlanType.Business && now < validUntil.Value.AddDays(GraceDays)
            ? AccountPlanState.Grace
            : AccountPlanState.ViewOnly;
    }
}
