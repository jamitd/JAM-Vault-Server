namespace Bit.Core.Billing.AccountPlans.Enums;

/// <summary>
/// What decided a discount. A plan has one discount at most, so a new one replaces the old one.
/// </summary>
public enum AccountPlanDiscountSource : byte
{
    /// <summary>Given by JAM staff on the admin site.</summary>
    Admin = 0,

    /// <summary>The family offer that comes with an employer's support plan.</summary>
    BusinessOffer = 1,

    /// <summary>The offer made to people who leave a business.</summary>
    BusinessLeaver = 2,
}
