using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Auth.Entities;

namespace Bit.Core.Auth.UserFeatures.WorkAccountLock;

public interface ILockWorkAccountCommand
{
    /// <summary>
    /// Revokes the user's membership of the organization, signs the account out everywhere and refuses new
    /// sign-ins. The organization must have claimed the account. Locking a locked account changes nothing.
    /// </summary>
    Task<CommandResult<AccountLock>> LockAsync(Guid organizationId, Guid userId);
}
