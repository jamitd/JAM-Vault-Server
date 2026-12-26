using System.Security.Claims;
using Bit.Api.Billing.Controllers;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Test.Common.AutoFixture.Attributes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

namespace Bit.Api.Test.Billing.Controllers;

public class AccountPlansControllerTests
{
    private static readonly DateTimeOffset _now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTime _later = new(2027, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetAsync_NotSignedIn_Throws()
    {
        var sut = CreateController(null, []);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(sut.GetAsync);
    }

    [Theory, BitAutoData]
    public async Task GetAsync_OwnPlan_IncludesItsEnd(Guid userId)
    {
        var sut = CreateController(userId, [Plan(null, AccountPlanType.Individual, _later)]);

        var plan = Assert.Single((await sut.GetAsync()).Data);

        Assert.Null(plan.OrganizationId);
        Assert.Equal(AccountPlanType.Individual, plan.Type);
        Assert.Equal(AccountPlanState.Active, plan.State);
        Assert.True(plan.IsOwner);
        Assert.Equal(_later, plan.ValidUntil);
    }

    [Theory]
    [BitAutoData(OrganizationUserType.Owner, OrganizationUserStatusType.Confirmed, true)]
    [BitAutoData(OrganizationUserType.Owner, OrganizationUserStatusType.Accepted, false)]
    [BitAutoData(OrganizationUserType.Admin, OrganizationUserStatusType.Confirmed, false)]
    [BitAutoData(OrganizationUserType.User, OrganizationUserStatusType.Confirmed, false)]
    public async Task GetAsync_OrganizationPlan_OnlyTellsOwnersWhenItEnds(
        OrganizationUserType type, OrganizationUserStatusType status, bool isOwner, Guid userId, Guid organizationId)
    {
        var sut = CreateController(userId,
            [Plan(organizationId, AccountPlanType.Family, _later)],
            new OrganizationUser { OrganizationId = organizationId, Type = type, Status = status });

        var plan = Assert.Single((await sut.GetAsync()).Data);

        Assert.Equal(organizationId, plan.OrganizationId);
        Assert.Equal(AccountPlanType.Family, plan.Type);
        Assert.Equal(isOwner, plan.IsOwner);
        Assert.Equal(isOwner ? _later : null, plan.ValidUntil);
    }

    [Theory, BitAutoData]
    public async Task GetAsync_EndedPlan_ReportsItsState(Guid userId)
    {
        var sut = CreateController(userId,
            [Plan(null, AccountPlanType.Individual, _now.UtcDateTime.AddDays(-1))]);

        Assert.Equal(AccountPlanState.Grace, Assert.Single((await sut.GetAsync()).Data).State);
    }

    [Theory, BitAutoData]
    public async Task GetAsync_OrganizationWithoutPlan_IsLeftOut(Guid userId, Guid organizationId)
    {
        var sut = CreateController(userId,
            [new AccountPlanSource { OrganizationId = organizationId }]);

        Assert.Empty((await sut.GetAsync()).Data);
    }

    private static AccountPlanSource Plan(Guid? organizationId, AccountPlanType type, DateTime? validUntil) => new()
    {
        OrganizationId = organizationId,
        PlanId = Guid.NewGuid(),
        Type = type,
        ValidUntil = validUntil,
    };

    private static AccountPlansController CreateController(
        Guid? userId, AccountPlanSource[] sources, params OrganizationUser[] memberships)
    {
        var userService = Substitute.For<IUserService>();
        userService.GetProperUserId(Arg.Any<ClaimsPrincipal>()).Returns(userId);
        var accountPlanRepository = Substitute.For<IAccountPlanRepository>();
        accountPlanRepository.GetManySourcesByUserIdAsync(userId ?? default).Returns(sources);
        var organizationUserRepository = Substitute.For<IOrganizationUserRepository>();
        organizationUserRepository.GetManyByUserAsync(userId ?? default).Returns(memberships);

        return new AccountPlansController(
            accountPlanRepository, organizationUserRepository, userService, new FakeTimeProvider(_now))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
    }
}
