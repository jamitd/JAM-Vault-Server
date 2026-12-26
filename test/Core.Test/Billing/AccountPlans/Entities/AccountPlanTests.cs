using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Entities;

public class AccountPlanTests
{
    private static readonly DateTime _now = new(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(AccountPlanType.Business, null, AccountPlanState.Active)]
    [InlineData(AccountPlanType.Business, 1, AccountPlanState.Active)]
    [InlineData(AccountPlanType.Business, 0, AccountPlanState.ViewOnly)]
    [InlineData(AccountPlanType.Individual, 1, AccountPlanState.Active)]
    [InlineData(AccountPlanType.Individual, 0, AccountPlanState.Grace)]
    [InlineData(AccountPlanType.Family, -13, AccountPlanState.Grace)]
    [InlineData(AccountPlanType.Family, -14, AccountPlanState.ViewOnly)]
    public void GetState_DependsOnTypeAndEndDate(AccountPlanType type, int? daysLeft, AccountPlanState expected)
    {
        var plan = new AccountPlan
        {
            Type = type,
            ValidUntil = daysLeft.HasValue ? _now.AddDays(daysLeft.Value) : null,
        };

        Assert.Equal(expected, plan.GetState(_now));
    }

    [Theory]
    [InlineData(AccountPlanType.Business)]
    [InlineData(AccountPlanType.Family)]
    public void GetState_Suspended_IsViewOnlyEvenWhenPaid(AccountPlanType type)
    {
        var plan = new AccountPlan { Type = type, ValidUntil = _now.AddYears(1), SuspendedDate = _now };

        Assert.Equal(AccountPlanState.ViewOnly, plan.GetState(_now));
    }
}
