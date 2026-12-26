using Bit.Core.AdminConsole.Models.Data;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.Interfaces;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.RevokeUser.v2;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Enums;
using Bit.Core.Platform.Push;
using Bit.Core.Repositories;

namespace Bit.Core.Auth.UserFeatures.WorkAccountLock;

public class LockWorkAccountCommand(
    IAccountLockRepository accountLockRepository,
    IOrganizationUserRepository organizationUserRepository,
    IUserRepository userRepository,
    IGetOrganizationUsersClaimedStatusQuery claimedStatusQuery,
    IRevokeOrganizationUserCommand revokeOrganizationUserCommand,
    IPushNotificationService pushNotificationService,
    TimeProvider timeProvider) : ILockWorkAccountCommand
{
    public async Task<CommandResult<AccountLock>> LockAsync(Guid organizationId, Guid userId)
    {
        var existingLock = await accountLockRepository.GetByUserIdAsync(userId);
        if (existingLock is not null)
        {
            return existingLock.OrganizationId == organizationId ? existingLock : new LockedByAnotherOrganization();
        }

        var organizationUser = await organizationUserRepository.GetByOrganizationAsync(organizationId, userId);
        var user = await userRepository.GetByIdAsync(userId);
        if (organizationUser is null || user is null)
        {
            return new MemberNotFound();
        }

        var claimed = await claimedStatusQuery.GetUsersOrganizationClaimedStatusAsync(
            organizationId, [organizationUser.Id]);
        if (!claimed.TryGetValue(organizationUser.Id, out var isClaimed) || !isClaimed)
        {
            return new AccountNotClaimed();
        }

        // Revoking comes first because it refuses to remove the last owner, who must not be locked out either.
        if (organizationUser.Status != OrganizationUserStatusType.Revoked)
        {
            var results = await revokeOrganizationUserCommand.RevokeUsersAsync(new RevokeOrganizationUsersRequest(
                organizationId, [organizationUser.Id], new SystemUser(EventSystemUser.PublicApi),
                RevocationReason.Manual));
            var result = results.Single().Result;
            if (result.IsError)
            {
                return result.AsError;
            }
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var accountLock = new AccountLock
        {
            UserId = userId,
            OrganizationId = organizationId,
            CreationDate = now,
            DeletionDate = now.AddDays(AccountLock.DaysUntilDeletion),
        };
        await accountLockRepository.CreateAsync(accountLock);

        // A new stamp keeps old sessions dead even if the account is unlocked later.
        user.SecurityStamp = Guid.NewGuid().ToString();
        user.RevisionDate = user.AccountRevisionDate = now;
        await userRepository.ReplaceAsync(user);
        await pushNotificationService.PushLogOutAsync(userId);

        return accountLock;
    }
}
