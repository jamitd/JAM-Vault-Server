using AutoMapper;
using Bit.Core.Partner.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CorePartnerFamilyClaim = Bit.Core.Partner.Entities.PartnerFamilyClaim;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerFamilyClaimRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CorePartnerFamilyClaim, PartnerFamilyClaim, Guid>(
        serviceScopeFactory, mapper, context => context.PartnerFamilyClaims), IPartnerFamilyClaimRepository
{
    public async Task<CorePartnerFamilyClaim?> GetByOrganizationIdAsync(Guid organizationId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.PartnerFamilyClaims
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.OrganizationId == organizationId);
        return Mapper.Map<CorePartnerFamilyClaim>(result);
    }

    public async Task<ICollection<CorePartnerFamilyClaim>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerFamilyClaims
            .AsNoTracking()
            .Where(e => dbContext.PartnerMembers.Any(
                m => m.Id == e.PartnerMemberId && m.PartnerBusinessId == partnerBusinessId))
            .ToListAsync();
        return Mapper.Map<List<CorePartnerFamilyClaim>>(results);
    }
}
