using AutoMapper;
using Bit.Core.Partner.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CorePartnerBusiness = Bit.Core.Partner.Entities.PartnerBusiness;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerBusinessRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CorePartnerBusiness, PartnerBusiness, Guid>(
        serviceScopeFactory, mapper, context => context.PartnerBusinesses), IPartnerBusinessRepository
{
    public async Task<CorePartnerBusiness?> GetByExternalIdAsync(string externalId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.PartnerBusinesses
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.ExternalId == externalId);
        return Mapper.Map<CorePartnerBusiness>(result);
    }

    public async Task<CorePartnerBusiness?> GetByOrganizationIdAsync(Guid organizationId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.PartnerBusinesses
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.OrganizationId == organizationId);
        return Mapper.Map<CorePartnerBusiness>(result);
    }

    public async Task<ICollection<CorePartnerBusiness>> GetManyAsync()
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerBusinesses
            .AsNoTracking()
            .ToListAsync();
        return Mapper.Map<List<CorePartnerBusiness>>(results);
    }

    public async Task<ICollection<CorePartnerBusiness>> GetManyWaitingForDomainAsync()
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerBusinesses
            .AsNoTracking()
            .Where(b => b.FirstOwnerEmail != null || dbContext.OrganizationDomains
                .Any(d => d.OrganizationId == b.OrganizationId && d.VerifiedDate == null))
            .ToListAsync();
        return Mapper.Map<List<CorePartnerBusiness>>(results);
    }
}
