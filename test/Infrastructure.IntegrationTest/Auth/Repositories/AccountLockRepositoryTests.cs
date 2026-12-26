using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Repositories;
using Bit.Infrastructure.IntegrationTest.AdminConsole;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Auth.Repositories;

public class AccountLockRepositoryTests
{
    [Theory, DatabaseData]
    public async Task CreateReadAndDelete_RoundTrips(
        IAccountLockRepository accountLockRepository, IUserRepository userRepository)
    {
        var user = await userRepository.CreateTestUserAsync();
        var deletionDate = new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Null(await accountLockRepository.GetByUserIdAsync(user.Id));

        var created = await accountLockRepository.CreateAsync(new AccountLock
        {
            UserId = user.Id,
            OrganizationId = Guid.NewGuid(),
            DeletionDate = deletionDate,
        });

        var actual = await accountLockRepository.GetByUserIdAsync(user.Id);
        Assert.NotNull(actual);
        Assert.Equal(created.OrganizationId, actual.OrganizationId);
        Assert.Equal(deletionDate, actual.DeletionDate);

        await accountLockRepository.DeleteAsync(actual);
        Assert.Null(await accountLockRepository.GetByUserIdAsync(user.Id));
    }

    [Theory, DatabaseData]
    public async Task DeletingTheUser_DeletesTheLock(
        IAccountLockRepository accountLockRepository, IUserRepository userRepository)
    {
        var user = await userRepository.CreateTestUserAsync();
        await accountLockRepository.CreateAsync(new AccountLock
        {
            UserId = user.Id,
            DeletionDate = DateTime.UtcNow,
        });

        await userRepository.DeleteAsync(user);

        Assert.Null(await accountLockRepository.GetByUserIdAsync(user.Id));
    }
}
