using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Xunit;

namespace Bit.Core.Test.Partner.Models;

public class PartnerFamilyTermsTests
{
    private static readonly DateTime _now = new(2027, 3, 1, 9, 0, 0, DateTimeKind.Utc);

    [Theory]
    // A free vault stays free for 60 days, however the offer gets worse.
    [InlineData(PartnerFamilyOffer.None, null, null, 60, 25)]
    [InlineData(PartnerFamilyOffer.HalfPrice, null, null, 60, 50)]
    // Someone who has paid gets the 60 days on top when the offer ends, and keeps what they paid for otherwise.
    [InlineData(PartnerFamilyOffer.None, 200, null, 260, 25)]
    [InlineData(PartnerFamilyOffer.HalfPrice, 200, null, 200, 50)]
    [InlineData(PartnerFamilyOffer.None, -5, null, 60, 25)]
    // Coming back does not start the 60 days again.
    [InlineData(PartnerFamilyOffer.HalfPrice, null, -20, 40, 50)]
    [InlineData(PartnerFamilyOffer.HalfPrice, 200, -20, 200, 50)]
    [InlineData(PartnerFamilyOffer.Free, 200, -20, null, 100)]
    public void Get_ReturnsTheEndAndTheDiscount(PartnerFamilyOffer offer, int? paidDays, int? endedDays,
        int? expectedDays, int expectedPercentOff)
    {
        var claim = new PartnerFamilyClaim { PaidUntil = AddDays(paidDays), EndedDate = AddDays(endedDays) };

        var terms = PartnerFamilyTerms.Get(claim, offer, _now);

        Assert.Equal(AddDays(expectedDays), terms.ValidUntil);
        Assert.Equal(expectedPercentOff, terms.Discount!.PercentOff);
        Assert.Equal(AccountPlanDiscountDuration.EveryPayment, terms.Discount.Duration);
        Assert.Equal(offer == PartnerFamilyOffer.None
            ? AccountPlanDiscountSource.BusinessLeaver
            : AccountPlanDiscountSource.BusinessOffer, terms.Discount.Source);
    }

    private static DateTime? AddDays(int? days) => days is null ? null : _now.AddDays(days.Value);
}
