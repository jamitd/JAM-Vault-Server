using AutoMapper;
using Bit.Core.AccountDeletion.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoreScheduledDeletion = Bit.Core.AccountDeletion.Entities.ScheduledDeletion;

namespace Bit.Infrastructure.EntityFramework.AccountDeletion;

public class ScheduledDeletionRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CoreScheduledDeletion, ScheduledDeletion, Guid>(
        serviceScopeFactory, mapper, context => context.ScheduledDeletions), IScheduledDeletionRepository
{
    public async Task<ICollection<CoreScheduledDeletion>> GetManyAsync()
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        return Mapper.Map<List<CoreScheduledDeletion>>(await dbContext.ScheduledDeletions.AsNoTracking().ToListAsync());
    }
}
