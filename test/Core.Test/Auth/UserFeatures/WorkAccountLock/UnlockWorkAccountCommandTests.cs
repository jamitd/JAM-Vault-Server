using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.RestoreUser.v1;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Auth.UserFeatures.WorkAccountLock;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Exceptions;
using Bit.Core.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bit.Core.Test.Auth.UserFeatures.WorkAccountLock;

[SutProviderCustomize]
public class UnlockWorkAccountCommandTests
{
    [Theory, BitAutoData]
    public async Task UnlockAsync_RestoresMembershipThenRemovesLock(
        Guid organizationId, Guid userId, SutProvider<UnlockWorkAccountCommand> sutProvider)
    {
        var (accountLock, member) = Arrange(sutProvider, organizationId, userId);

        var result = await sutProvider.Sut.UnlockAsync(organizationId, userId);

        Assert.True(result.IsSuccess);
        Received.InOrder(() =>
        {
            sutProvider.GetDependency<IRestoreOrganizationUserCommand>()
                .RestoreUserAsync(member, EventSystemUser.PublicApi);
            sutProvider.GetDependency<IAccountLockRepository>().DeleteAsync(accountLock);
        });
    }

    [Theory, BitAutoData]
    public async Task UnlockAsync_RestoreRefused_StaysLocked(
        Guid organizationId, Guid userId, SutProvider<UnlockWorkAccountCommand> sutProvider)
    {
        var (_, member) = Arrange(sutProvider, organizationId, userId);
        sutProvider.GetDependency<IRestoreOrganizationUserCommand>()
            .RestoreUserAsync(member, EventSystemUser.PublicApi).ThrowsAsync(new BadRequestException("No seats."));

        var result = await sutProvider.Sut.UnlockAsync(organizationId, userId);

        Assert.Equal("No seats.", Assert.IsType<RestoreFailed>(result.AsError).Message);
        await sutProvider.GetDependency<IAccountLockRepository>().DidNotReceiveWithAnyArgs().DeleteAsync(default!);
    }

    [Theory, BitAutoData]
    public async Task UnlockAsync_LockedByAnotherOrganization_StaysLocked(
        Guid organizationId, Guid otherOrganizationId, Guid userId,
        SutProvider<UnlockWorkAccountCommand> sutProvider)
    {
        Arrange(sutProvider, otherOrganizationId, userId);

        var result = await sutProvider.Sut.UnlockAsync(organizationId, userId);

        Assert.IsType<LockedByAnotherOrganization>(result.AsError);
        await sutProvider.GetDependency<IAccountLockRepository>().DidNotReceiveWithAnyArgs().DeleteAsync(default!);
    }

    private static (AccountLock, OrganizationUser) Arrange(
        SutProvider<UnlockWorkAccountCommand> sutProvider, Guid organizationId, Guid userId)
    {
        var accountLock = new AccountLock { UserId = userId, OrganizationId = organizationId };
        var member = new OrganizationUser { Status = OrganizationUserStatusType.Revoked };
        sutProvider.GetDependency<IAccountLockRepository>().GetByUserIdAsync(userId).Returns(accountLock);
        sutProvider.GetDependency<IOrganizationUserRepository>()
            .GetByOrganizationAsync(organizationId, userId).Returns(member);
        return (accountLock, member);
    }
}
