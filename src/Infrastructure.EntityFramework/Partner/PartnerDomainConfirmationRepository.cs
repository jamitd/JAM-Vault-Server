using AutoMapper;
using Bit.Core.Partner.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CorePartnerDomainConfirmation = Bit.Core.Partner.Entities.PartnerDomainConfirmation;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerDomainConfirmationRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : BaseEntityFrameworkRepository(serviceScopeFactory, mapper), IPartnerDomainConfirmationRepository
{
    public async Task CreateAsync(CorePartnerDomainConfirmation confirmation)
    {
        confirmation.SetNewId();
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        dbContext.PartnerDomainConfirmations.Add(Mapper.Map<PartnerDomainConfirmation>(confirmation));
        await dbContext.SaveChangesAsync();
    }

    public async Task<ICollection<CorePartnerDomainConfirmation>> GetManyByPartnerBusinessIdAsync(
        Guid partnerBusinessId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerDomainConfirmations
            .AsNoTracking()
            .Where(c => c.PartnerBusinessId == partnerBusinessId)
            .OrderBy(c => c.CreationDate)
            .ToListAsync();
        return Mapper.Map<List<CorePartnerDomainConfirmation>>(results);
    }
}
