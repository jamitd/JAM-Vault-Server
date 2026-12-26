using Bit.Core.Auth.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Auth.Repositories;

public interface IAccountLockRepository : IRepository<AccountLock, Guid>
{
    Task<AccountLock?> GetByUserIdAsync(Guid userId);
}
