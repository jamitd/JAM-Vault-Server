using Bit.Core.Billing.AccountPlans.Enums;

namespace Bit.Core.Billing.AccountPlans.Models;

public record AccountPlanDiscountTerms(
    int PercentOff, AccountPlanDiscountDuration Duration, AccountPlanDiscountSource Source, string Reason);

/// <param name="ValidUntil">When the plan ends, or null when it runs until it is suspended.</param>
/// <param name="Discount">Null for full price.</param>
public record AccountPlanTerms(DateTime? ValidUntil, AccountPlanDiscountTerms? Discount);
