using AutoMapper;
using Bit.Core.Partner.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CorePartnerMember = Bit.Core.Partner.Entities.PartnerMember;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerMemberRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CorePartnerMember, PartnerMember, Guid>(
        serviceScopeFactory, mapper, context => context.PartnerMembers), IPartnerMemberRepository
{
    public async Task<CorePartnerMember?> GetByExternalIdAsync(Guid partnerBusinessId, string externalId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.PartnerMembers
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.PartnerBusinessId == partnerBusinessId && e.ExternalId == externalId);
        return Mapper.Map<CorePartnerMember>(result);
    }

    public async Task<ICollection<CorePartnerMember>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerMembers
            .AsNoTracking()
            .Where(e => e.PartnerBusinessId == partnerBusinessId)
            .ToListAsync();
        return Mapper.Map<List<CorePartnerMember>>(results);
    }
}
