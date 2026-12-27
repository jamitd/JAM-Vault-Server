using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

public class MoveAccountPlanCommandTests
{
    private static readonly DateTime _now = new(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _soon = new(2027, 3, 31);

    private readonly IAccountPlanDiscountRepository _discounts = Substitute.For<IAccountPlanDiscountRepository>();
    private readonly IOrganizationUserRepository _members = Substitute.For<IOrganizationUserRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IInviteFamilyCommand _inviteFamily = Substitute.For<IInviteFamilyCommand>();
    private readonly IInviteIndividualCommand _inviteIndividual = Substitute.For<IInviteIndividualCommand>();
    private readonly ISaveAccountPlanCommand _save = Substitute.For<ISaveAccountPlanCommand>();
    private readonly MoveAccountPlanCommand _sut;

    private readonly User _user = new() { Id = Guid.NewGuid(), Email = "alex@example.com" };
    private readonly Organization _family = new() { Id = Guid.NewGuid() };

    public MoveAccountPlanCommandTests()
    {
        _users.GetByIdAsync(_user.Id).Returns(_user);
        _sut = new MoveAccountPlanCommand(_discounts, _members, _users, _inviteFamily, _inviteIndividual, _save,
            new FakeTimeProvider(_now));
    }

    [Fact]
    public async Task ToFamilyAsync_KeepsTerms_AndEndsOldPlanInThirtyDays()
    {
        var plan = Plan(_now.AddYears(1));
        _discounts.GetByAccountPlanIdAsync(plan.Id).Returns(new AccountPlanDiscount
        {
            PercentOff = 25,
            Duration = AccountPlanDiscountDuration.EveryPayment,
            Source = AccountPlanDiscountSource.BusinessLeaver,
            Reason = "Left a business",
        });
        _inviteFamily.InviteAsync(default!, default!, default, default!).ReturnsForAnyArgs(_family);

        var result = await _sut.ToFamilyAsync(_user, plan, "Reed", 6);

        Assert.Same(_family, result.AsSuccess);
        await _inviteFamily.Received(1).InviteAsync("Reed", _user.Email, 6, new AccountPlanTerms(
            plan.ValidUntil, new AccountPlanDiscountTerms(25, AccountPlanDiscountDuration.EveryPayment,
                AccountPlanDiscountSource.BusinessLeaver, "Left a business")));
        await _save.Received(1).SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Individual, _user.Id, _soon, false));
    }

    [Fact]
    public async Task ToFamilyAsync_PlanEndsSoonerAnyway_LeavesItsEnd()
    {
        _inviteFamily.InviteAsync(default!, default!, default, default!).ReturnsForAnyArgs(_family);

        await _sut.ToFamilyAsync(_user, Plan(_now.AddDays(5)), "Reed", 6);

        await _save.DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Fact]
    public async Task ToFamilyAsync_Refused_LeavesOldPlan()
    {
        _inviteFamily.InviteAsync(default!, default!, default, default!).ReturnsForAnyArgs(new InvalidFamilyName());

        var result = await _sut.ToFamilyAsync(_user, Plan(null), "", 6);

        Assert.True(result.IsError);
        await _save.DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task ToIndividualAsync_NotOneOwner_IsRefused(int owners)
    {
        SetOwners(Enumerable.Range(0, owners).Select(_ => OrganizationUserStatusType.Confirmed));

        var result = await _sut.ToIndividualAsync(_family, Plan(null));

        Assert.IsType<NoSingleOwner>(result.AsError);
        await _inviteIndividual.DidNotReceiveWithAnyArgs().InviteAsync(default!, default!);
    }

    [Fact]
    public async Task ToIndividualAsync_GivesOwnerThePlan_AndEndsFamilyInThirtyDays()
    {
        SetOwners([OrganizationUserStatusType.Confirmed, OrganizationUserStatusType.Invited]);
        _inviteIndividual.InviteAsync(default!, default!).ReturnsForAnyArgs(new InviteIndividualResult(null, _user.Id));
        var plan = new AccountPlan { Id = Guid.NewGuid(), OrganizationId = _family.Id, Type = AccountPlanType.Family };

        var result = await _sut.ToIndividualAsync(_family, plan);

        Assert.Equal(_user.Id, result.AsSuccess);
        await _save.Received(1).SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Family, _family.Id, _soon, false));
    }

    private AccountPlan Plan(DateTime? validUntil) => new()
    {
        Id = Guid.NewGuid(),
        UserId = _user.Id,
        Type = AccountPlanType.Individual,
        ValidUntil = validUntil,
    };

    private void SetOwners(IEnumerable<OrganizationUserStatusType> statuses) =>
        _members.GetManyByOrganizationAsync(_family.Id, OrganizationUserType.Owner).Returns(statuses
            .Select(s => new OrganizationUser { UserId = _user.Id, Status = s }).ToList());
}
