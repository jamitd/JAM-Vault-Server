using AutoMapper;
using Bit.Core.Partner.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CorePartnerSharedVault = Bit.Core.Partner.Entities.PartnerSharedVault;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerSharedVaultRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CorePartnerSharedVault, PartnerSharedVault, Guid>(
        serviceScopeFactory, mapper, context => context.PartnerSharedVaults), IPartnerSharedVaultRepository
{
    public async Task<ICollection<CorePartnerSharedVault>> GetManyByOrganizationIdAsync(Guid organizationId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerSharedVaults
            .AsNoTracking()
            .Where(v => dbContext.Collections
                .Any(c => c.Id == v.CollectionId && c.OrganizationId == organizationId))
            .ToListAsync();
        return Mapper.Map<List<CorePartnerSharedVault>>(results);
    }
}
