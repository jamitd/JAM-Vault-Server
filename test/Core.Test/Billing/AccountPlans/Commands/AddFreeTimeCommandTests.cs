using Bit.Core.Billing.AccountPlans;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

public class AddFreeTimeCommandTests
{
    private static readonly DateTime _now = new(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc);
    private readonly ISaveAccountPlanCommand _save = Substitute.For<ISaveAccountPlanCommand>();
    private readonly AddFreeTimeCommand _sut;

    public AddFreeTimeCommandTests()
    {
        _save.SaveAsync(Arg.Any<SaveAccountPlanRequest>()).Returns(new AccountPlan());
        _sut = new AddFreeTimeCommand(_save, new FakeTimeProvider(_now));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(-10)]
    public async Task AddAsync_CountsFromTheLaterOfTodayAndTheEnd(int endsInDays)
    {
        var plan = new AccountPlan
        {
            UserId = Guid.NewGuid(),
            Type = AccountPlanType.Individual,
            ValidUntil = _now.AddDays(endsInDays),
            SuspendedDate = _now,
        };

        var result = await _sut.AddAsync(plan, 60);

        Assert.True(result.IsSuccess);
        await _save.Received(1).SaveAsync(new SaveAccountPlanRequest(
            AccountPlanType.Individual, plan.UserId.Value, _now.AddDays(Math.Max(endsInDays, 0) + 60), true));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(731)]
    public async Task AddAsync_UnreasonableTime_IsRefused(int days)
    {
        var result = await _sut.AddAsync(new AccountPlan { UserId = Guid.NewGuid(), ValidUntil = _now }, days);

        Assert.IsType<InvalidFreeTime>(result.AsError);
        await _save.DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Fact]
    public async Task AddAsync_PlanWithoutEnd_IsRefused()
    {
        var result = await _sut.AddAsync(new AccountPlan { UserId = Guid.NewGuid() }, 30);

        Assert.IsType<PlanHasNoEndDate>(result.AsError);
    }
}
