using System.ComponentModel.DataAnnotations;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Billing.AccountPlans.Entities;

/// <summary>
/// Money off a plan's payments. It does not change what the plan allows.
/// </summary>
public class AccountPlanDiscount : ITableObject<Guid>
{
    public Guid Id { get; set; }
    public Guid AccountPlanId { get; set; }
    public byte PercentOff { get; set; }
    public AccountPlanDiscountDuration Duration { get; set; }
    public AccountPlanDiscountSource Source { get; set; }

    [MaxLength(200)]
    public string Reason { get; set; } = null!;
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
