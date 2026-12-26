using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.Interfaces;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.RevokeUser.v2;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Auth.UserFeatures.WorkAccountLock;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Models;
using Bit.Core.Platform.Push;
using Bit.Core.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using OneOf.Types;
using Xunit;

namespace Bit.Core.Test.Auth.UserFeatures.WorkAccountLock;

public class LockWorkAccountCommandTests
{
    private static readonly DateTimeOffset _now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly User _user = new() { Id = Guid.NewGuid(), SecurityStamp = "old-stamp" };
    private readonly OrganizationUser _member = new()
    {
        Id = Guid.NewGuid(),
        OrganizationId = Guid.NewGuid(),
        Status = OrganizationUserStatusType.Confirmed,
    };

    [Fact]
    public async Task LockAsync_ClaimedMember_RevokesLocksAndSignsOut()
    {
        var sutProvider = CreateSutProvider(isClaimed: true, revokeResult: new None());

        var result = await sutProvider.Sut.LockAsync(_member.OrganizationId, _user.Id);

        Assert.Equal(_user.Id, result.AsSuccess.UserId);
        Assert.Equal(_now.UtcDateTime.AddDays(30), result.AsSuccess.DeletionDate);
        Assert.NotEqual("old-stamp", _user.SecurityStamp);
        Received.InOrder(() =>
        {
            sutProvider.GetDependency<IRevokeOrganizationUserCommand>()
                .RevokeUsersAsync(Arg.Is<RevokeOrganizationUsersRequest>(r =>
                    r.OrganizationId == _member.OrganizationId &&
                    r.OrganizationUserIdsToRevoke.Single() == _member.Id));
            sutProvider.GetDependency<IAccountLockRepository>().CreateAsync(result.AsSuccess);
            sutProvider.GetDependency<IUserRepository>().ReplaceAsync(_user);
        });
        await sutProvider.GetDependency<IPushNotificationService>().Received(1)
            .PushAsync(Arg.Is<PushNotification<LogOutPushNotification>>(n => n.TargetId == _user.Id));
    }

    [Fact]
    public async Task LockAsync_NotClaimed_ChangesNothing()
    {
        var sutProvider = CreateSutProvider(isClaimed: false, revokeResult: new None());

        var result = await sutProvider.Sut.LockAsync(_member.OrganizationId, _user.Id);

        Assert.IsType<AccountNotClaimed>(result.AsError);
        await sutProvider.GetDependency<IRevokeOrganizationUserCommand>().DidNotReceiveWithAnyArgs()
            .RevokeUsersAsync(default!);
        await AssertNotLockedAsync(sutProvider);
    }

    [Fact]
    public async Task LockAsync_LastOwner_IsNotLocked()
    {
        var sutProvider = CreateSutProvider(isClaimed: true, revokeResult: new MustHaveConfirmedOwner());

        var result = await sutProvider.Sut.LockAsync(_member.OrganizationId, _user.Id);

        Assert.IsType<MustHaveConfirmedOwner>(result.AsError);
        await AssertNotLockedAsync(sutProvider);
    }

    [Fact]
    public async Task LockAsync_AlreadyRevoked_StillLocks()
    {
        _member.Status = OrganizationUserStatusType.Revoked;
        var sutProvider = CreateSutProvider(isClaimed: true, revokeResult: new UserAlreadyRevoked());

        var result = await sutProvider.Sut.LockAsync(_member.OrganizationId, _user.Id);

        Assert.True(result.IsSuccess);
        await sutProvider.GetDependency<IAccountLockRepository>().Received(1).CreateAsync(result.AsSuccess);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LockAsync_AlreadyLocked_ChangesNothing(bool sameOrganization)
    {
        var sutProvider = CreateSutProvider(isClaimed: true, revokeResult: new None());
        var existing = new AccountLock
        {
            UserId = _user.Id,
            OrganizationId = sameOrganization ? _member.OrganizationId : Guid.NewGuid(),
        };
        sutProvider.GetDependency<IAccountLockRepository>().GetByUserIdAsync(_user.Id).Returns(existing);

        var result = await sutProvider.Sut.LockAsync(_member.OrganizationId, _user.Id);

        Assert.Equal(sameOrganization, result.IsSuccess);
        await AssertNotLockedAsync(sutProvider);
    }

    [Fact]
    public async Task LockAsync_NotAMember_ReturnsNotFound()
    {
        var sutProvider = CreateSutProvider(isClaimed: true, revokeResult: new None());

        var result = await sutProvider.Sut.LockAsync(Guid.NewGuid(), _user.Id);

        Assert.IsType<MemberNotFound>(result.AsError);
    }

    private async Task AssertNotLockedAsync(SutProvider<LockWorkAccountCommand> sutProvider)
    {
        Assert.Equal("old-stamp", _user.SecurityStamp);
        await sutProvider.GetDependency<IAccountLockRepository>().DidNotReceiveWithAnyArgs().CreateAsync(default!);
        await sutProvider.GetDependency<IPushNotificationService>().DidNotReceiveWithAnyArgs()
            .PushAsync<LogOutPushNotification>(default!);
    }

    private SutProvider<LockWorkAccountCommand> CreateSutProvider(bool isClaimed, CommandResult revokeResult)
    {
        var sutProvider = new SutProvider<LockWorkAccountCommand>()
            .SetDependency<TimeProvider>(new FakeTimeProvider(_now))
            .Create();
        sutProvider.GetDependency<IUserRepository>().GetByIdAsync(_user.Id).Returns(_user);
        sutProvider.GetDependency<IOrganizationUserRepository>()
            .GetByOrganizationAsync(_member.OrganizationId, _user.Id).Returns(_member);
        sutProvider.GetDependency<IGetOrganizationUsersClaimedStatusQuery>()
            .GetUsersOrganizationClaimedStatusAsync(_member.OrganizationId, Arg.Any<IEnumerable<Guid>>())
            .Returns(new Dictionary<Guid, bool> { [_member.Id] = isClaimed });
        sutProvider.GetDependency<IRevokeOrganizationUserCommand>()
            .RevokeUsersAsync(Arg.Any<RevokeOrganizationUsersRequest>())
            .Returns([new BulkCommandResult(_member.Id, revokeResult)]);
        return sutProvider;
    }
}
