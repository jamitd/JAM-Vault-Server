using Bit.Core.Billing.AccountPlans.Enums;

namespace Bit.Core.Billing.AccountPlans.Models;

/// <summary>
/// The yearly prices of the plans that JAM Vault bills. Businesses are priced and billed by the customer portal.
/// </summary>
public static class AccountPlanPrices
{
    public const decimal Individual = 11.99m;
    public const decimal Family = 29.99m;
    public const decimal ExtraFamilyMember = 6m;
    public const int FamilyMembersIncluded = 6;
    public const int FamilyMembersMaximum = 10;

    /// <summary>
    /// The price for a year in pounds, or null when JAM Vault does not bill the plan.
    /// </summary>
    public static decimal? GetYearly(AccountPlanType type, int? seats, int percentOff = 0)
    {
        decimal? price = type switch
        {
            AccountPlanType.Individual => Individual,
            AccountPlanType.Family =>
                Family + ExtraFamilyMember * Math.Max(0, (seats ?? 0) - FamilyMembersIncluded),
            _ => null,
        };

        // Rounded down, so that a customer never pays more than the advertised percentage allows.
        return price is null ? null : Math.Floor(price.Value * (100 - percentOff)) / 100;
    }
}
