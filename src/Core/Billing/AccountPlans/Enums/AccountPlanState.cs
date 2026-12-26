namespace Bit.Core.Billing.AccountPlans.Enums;

public enum AccountPlanState : byte
{
    Active = 0,

    /// <summary>The paid period has ended, but nothing is restricted yet.</summary>
    Grace = 1,

    /// <summary>Items can be viewed and exported, but not added or changed.</summary>
    ViewOnly = 2,
}
