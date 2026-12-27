using Bit.Core.AccountDeletion.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.AccountDeletion.Repositories;

public interface IScheduledDeletionRepository : IRepository<ScheduledDeletion, Guid>
{
    Task<ICollection<ScheduledDeletion>> GetManyAsync();
}
