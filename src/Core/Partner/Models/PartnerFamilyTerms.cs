using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;

namespace Bit.Core.Partner.Models;

/// <summary>
/// What a family vault's plan becomes when the offer behind it starts, changes or ends.
/// </summary>
public static class PartnerFamilyTerms
{
    public static int GetPercentOff(PartnerFamilyOffer offer) => offer switch
    {
        PartnerFamilyOffer.Free => 100,
        PartnerFamilyOffer.HalfPrice => 50,
        _ => 25,
    };

    /// <param name="offer">The new offer, or None when it has ended.</param>
    public static AccountPlanTerms Get(PartnerFamilyClaim claim, PartnerFamilyOffer offer, DateTime now) => offer switch
    {
        PartnerFamilyOffer.Free => new AccountPlanTerms(null, new AccountPlanDiscountTerms(
            GetPercentOff(offer), AccountPlanDiscountDuration.EveryPayment, AccountPlanDiscountSource.BusinessOffer,
            "Free with an employer's support plan")),
        PartnerFamilyOffer.HalfPrice => new AccountPlanTerms(
            GetHalfPriceEnd(claim, now), new AccountPlanDiscountTerms(
                GetPercentOff(offer), AccountPlanDiscountDuration.EveryPayment, AccountPlanDiscountSource.BusinessOffer,
                "Half price with an employer's support plan")),
        _ => new AccountPlanTerms(
            Later(claim.PaidUntil, now).AddDays(PartnerFamilyClaim.FreeDaysAfterOffer), new AccountPlanDiscountTerms(
                GetPercentOff(offer), AccountPlanDiscountDuration.EveryPayment, AccountPlanDiscountSource.BusinessLeaver,
                "Used to have an employer's offer")),
    };

    /// <summary>Someone who had it free, or whose offer had ended, keeps the free time they were promised.</summary>
    private static DateTime GetHalfPriceEnd(PartnerFamilyClaim claim, DateTime now) =>
        Later(claim.PaidUntil, (claim.EndedDate ?? now).AddDays(PartnerFamilyClaim.FreeDaysAfterOffer));

    private static DateTime Later(DateTime? date, DateTime other) => date > other ? date.Value : other;
}
