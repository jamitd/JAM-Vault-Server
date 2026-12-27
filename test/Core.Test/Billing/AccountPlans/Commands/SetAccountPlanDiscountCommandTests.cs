using Bit.Core.Billing.AccountPlans;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

[SutProviderCustomize]
public class SetAccountPlanDiscountCommandTests
{
    [Theory]
    [BitAutoData(0, "Reason")]
    [BitAutoData(101, "Reason")]
    [BitAutoData(-5, "Reason")]
    [BitAutoData(50, " ")]
    public async Task SetAsync_InvalidTerms_SavesNothing(
        int percentOff, string reason, AccountPlan plan, SutProvider<SetAccountPlanDiscountCommand> sutProvider)
    {
        var result = await sutProvider.Sut.SetAsync(plan, Terms(percentOff, reason));

        Assert.IsType<InvalidDiscount>(result.AsError);
        await sutProvider.GetDependency<IAccountPlanDiscountRepository>().DidNotReceiveWithAnyArgs()
            .UpsertAsync(default!);
    }

    [Theory, BitAutoData]
    public async Task SetAsync_NoDiscountYet_CreatesOne(
        AccountPlan plan, SutProvider<SetAccountPlanDiscountCommand> sutProvider)
    {
        sutProvider.GetDependency<IAccountPlanDiscountRepository>().GetByAccountPlanIdAsync(plan.Id).ReturnsNull();

        var result = await sutProvider.Sut.SetAsync(plan, Terms(25, " Left a business "));

        Assert.True(result.IsSuccess);
        await sutProvider.GetDependency<IAccountPlanDiscountRepository>().Received(1).UpsertAsync(
            Arg.Is<AccountPlanDiscount>(d => d.AccountPlanId == plan.Id && d.PercentOff == 25 &&
                d.Duration == AccountPlanDiscountDuration.EveryPayment && d.Reason == "Left a business"));
    }

    [Theory, BitAutoData]
    public async Task SetAsync_ExistingDiscount_IsReplacedOrRemoved(
        AccountPlan plan, AccountPlanDiscount existing, SutProvider<SetAccountPlanDiscountCommand> sutProvider)
    {
        var repository = sutProvider.GetDependency<IAccountPlanDiscountRepository>();
        repository.GetByAccountPlanIdAsync(plan.Id).Returns(existing);

        await sutProvider.Sut.SetAsync(plan, Terms(100, "Reason"));
        Assert.Equal(100, existing.PercentOff);
        await repository.Received(1).UpsertAsync(existing);

        await sutProvider.Sut.SetAsync(plan, null);
        await repository.Received(1).DeleteAsync(existing);
    }

    private static AccountPlanDiscountTerms Terms(int percentOff, string reason) =>
        new(percentOff, AccountPlanDiscountDuration.EveryPayment, AccountPlanDiscountSource.Admin, reason);
}
