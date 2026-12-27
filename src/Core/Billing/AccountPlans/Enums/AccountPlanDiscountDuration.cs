namespace Bit.Core.Billing.AccountPlans.Enums;

public enum AccountPlanDiscountDuration : byte
{
    /// <summary>The next payment only.</summary>
    NextPayment = 0,

    /// <summary>Every payment, for as long as the plan keeps renewing.</summary>
    EveryPayment = 1,
}
