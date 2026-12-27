using AutoMapper;
using Bit.Core.Auth.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoreAccountLock = Bit.Core.Auth.Entities.AccountLock;
using EfAccountLock = Bit.Infrastructure.EntityFramework.Auth.Models.AccountLock;

namespace Bit.Infrastructure.EntityFramework.Auth.Repositories;

public class AccountLockRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CoreAccountLock, EfAccountLock, Guid>(
        serviceScopeFactory, mapper, context => context.AccountLocks), IAccountLockRepository
{
    public async Task<CoreAccountLock?> GetByUserIdAsync(Guid userId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.AccountLocks
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId);
        return Mapper.Map<CoreAccountLock>(result);
    }

    public async Task<ICollection<CoreAccountLock>> GetManyDueAsync(DateTime now)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.AccountLocks
            .AsNoTracking()
            .Where(e => e.DeletionDate <= now)
            .ToListAsync();
        return Mapper.Map<List<CoreAccountLock>>(results);
    }
}
