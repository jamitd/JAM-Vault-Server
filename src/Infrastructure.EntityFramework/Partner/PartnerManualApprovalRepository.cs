using AutoMapper;
using Bit.Core.Partner.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CorePartnerManualApproval = Bit.Core.Partner.Entities.PartnerManualApproval;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerManualApprovalRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : BaseEntityFrameworkRepository(serviceScopeFactory, mapper), IPartnerManualApprovalRepository
{
    public async Task CreateAsync(CorePartnerManualApproval approval)
    {
        approval.SetNewId();
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        dbContext.PartnerManualApprovals.Add(Mapper.Map<PartnerManualApproval>(approval));
        await dbContext.SaveChangesAsync();
    }

    public async Task UpdateOutcomeAsync(CorePartnerManualApproval approval)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        await dbContext.PartnerManualApprovals
            .Where(a => a.Id == approval.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(a => a.ProcessedDate, approval.ProcessedDate)
                .SetProperty(a => a.Problem, approval.Problem));
    }

    public async Task<ICollection<CorePartnerManualApproval>> GetManyByPartnerBusinessIdAsync(
        Guid partnerBusinessId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.PartnerManualApprovals
            .AsNoTracking()
            .Where(a => a.PartnerBusinessId == partnerBusinessId)
            .OrderBy(a => a.CreationDate)
            .ToListAsync();
        return Mapper.Map<List<CorePartnerManualApproval>>(results);
    }
}
