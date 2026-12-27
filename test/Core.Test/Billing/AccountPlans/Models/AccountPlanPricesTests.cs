using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Models;

public class AccountPlanPricesTests
{
    [Theory]
    [InlineData(AccountPlanType.Individual, null, 0, "11.99")]
    [InlineData(AccountPlanType.Individual, null, 100, "0")]
    [InlineData(AccountPlanType.Family, 6, 0, "29.99")]
    [InlineData(AccountPlanType.Family, null, 0, "29.99")]
    [InlineData(AccountPlanType.Family, 10, 0, "53.99")]
    [InlineData(AccountPlanType.Family, 6, 50, "14.99")]
    [InlineData(AccountPlanType.Family, 6, 25, "22.49")]
    public void GetYearly_ReturnsAgreedPrice(AccountPlanType type, int? seats, int percentOff, string expected)
    {
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            AccountPlanPrices.GetYearly(type, seats, percentOff));
    }

    [Fact]
    public void GetYearly_Business_IsPricedElsewhere()
    {
        Assert.Null(AccountPlanPrices.GetYearly(AccountPlanType.Business, 20));
    }
}
