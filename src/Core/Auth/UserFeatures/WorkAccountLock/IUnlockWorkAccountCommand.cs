using Bit.Core.AdminConsole.Utilities.v2.Results;

namespace Bit.Core.Auth.UserFeatures.WorkAccountLock;

public interface IUnlockWorkAccountCommand
{
    /// <summary>
    /// Restores the user's membership and allows them to sign in again. Does nothing if the account is not locked.
    /// </summary>
    Task<CommandResult> UnlockAsync(Guid organizationId, Guid userId);
}
