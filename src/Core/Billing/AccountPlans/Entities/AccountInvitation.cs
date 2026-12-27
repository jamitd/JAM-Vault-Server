using System.ComponentModel.DataAnnotations;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Billing.AccountPlans.Entities;

/// <summary>
/// An individual plan that is waiting for its holder to create an account. It is deleted once they have.
/// </summary>
public class AccountInvitation : ITableObject<Guid>
{
    public const int DaysToAccept = 14;

    public Guid Id { get; set; }

    [MaxLength(256)]
    public string Email { get; set; } = null!;
    public DateTime? ValidUntil { get; set; }

    /// <summary>The discount to give the plan, or null for none.</summary>
    public byte? PercentOff { get; set; }
    public AccountPlanDiscountDuration DiscountDuration { get; set; }

    [MaxLength(200)]
    public string? DiscountReason { get; set; }
    public DateTime SentDate { get; set; } = DateTime.UtcNow;
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
