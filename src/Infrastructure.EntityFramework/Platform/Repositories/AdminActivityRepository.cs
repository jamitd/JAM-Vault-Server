using AutoMapper;
using Bit.Core.Platform.AdminActivity;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoreAdminActivity = Bit.Core.Platform.AdminActivity.AdminActivity;
using EfAdminActivity = Bit.Infrastructure.EntityFramework.Platform.Models.AdminActivity;

namespace Bit.Infrastructure.EntityFramework.Platform.Repositories;

public class AdminActivityRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : BaseEntityFrameworkRepository(serviceScopeFactory, mapper), IAdminActivityRepository
{
    public async Task CreateAsync(CoreAdminActivity activity)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        dbContext.AdminActivities.Add(Mapper.Map<EfAdminActivity>(activity));
        await dbContext.SaveChangesAsync();
    }

    public async Task<ICollection<CoreAdminActivity>> GetManyAsync(Guid? targetId, int skip, int take)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.AdminActivities
            .AsNoTracking()
            .Where(a => targetId == null || a.TargetId == targetId)
            .OrderByDescending(a => a.CreationDate)
            .ThenByDescending(a => a.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
        return Mapper.Map<List<CoreAdminActivity>>(results);
    }
}
