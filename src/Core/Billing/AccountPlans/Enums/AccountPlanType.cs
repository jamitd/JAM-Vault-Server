namespace Bit.Core.Billing.AccountPlans.Enums;

public enum AccountPlanType : byte
{
    /// <summary>A business, held by its organization.</summary>
    Business = 0,

    /// <summary>One person, held by their user account.</summary>
    Individual = 1,

    /// <summary>A family, held by the family's organization.</summary>
    Family = 2,
}
