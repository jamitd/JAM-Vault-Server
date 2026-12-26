using AutoMapper;
using Bit.Core.Partner.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CorePartnerEvent = Bit.Core.Partner.Entities.PartnerEvent;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerEventRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CorePartnerEvent, PartnerEvent, Guid>(
        serviceScopeFactory, mapper, context => context.PartnerEvents), IPartnerEventRepository
{
    public async Task<ICollection<CorePartnerEvent>> GetManyDueAsync(DateTime now, int limit)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerEvents
            .AsNoTracking()
            .Where(e => e.NextAttemptDate <= now)
            .OrderBy(e => e.NextAttemptDate)
            .ThenBy(e => e.Id)
            .Take(limit)
            .ToListAsync();
        return Mapper.Map<List<CorePartnerEvent>>(results);
    }
}
