using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.RestoreUser.v1;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Auth.Repositories;
using Bit.Core.Enums;
using Bit.Core.Exceptions;
using Bit.Core.Repositories;
using OneOf.Types;

namespace Bit.Core.Auth.UserFeatures.WorkAccountLock;

public class UnlockWorkAccountCommand(
    IAccountLockRepository accountLockRepository,
    IOrganizationUserRepository organizationUserRepository,
    IRestoreOrganizationUserCommand restoreOrganizationUserCommand) : IUnlockWorkAccountCommand
{
    public async Task<CommandResult> UnlockAsync(Guid organizationId, Guid userId)
    {
        var accountLock = await accountLockRepository.GetByUserIdAsync(userId);
        if (accountLock is null)
        {
            return new None();
        }

        if (accountLock.OrganizationId != organizationId)
        {
            return new LockedByAnotherOrganization();
        }

        var organizationUser = await organizationUserRepository.GetByOrganizationAsync(organizationId, userId);
        if (organizationUser is null)
        {
            return new MemberNotFound();
        }

        // Restoring comes first because it can be refused, for example when no seat is free.
        if (organizationUser.Status == OrganizationUserStatusType.Revoked)
        {
            try
            {
                await restoreOrganizationUserCommand.RestoreUserAsync(organizationUser, EventSystemUser.PublicApi);
            }
            catch (BadRequestException exception)
            {
                return new RestoreFailed(exception.Message);
            }
        }

        await accountLockRepository.DeleteAsync(accountLock);
        return new None();
    }
}
