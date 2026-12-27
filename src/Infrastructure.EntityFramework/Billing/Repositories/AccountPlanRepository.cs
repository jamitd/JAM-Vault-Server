using AutoMapper;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Enums;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoreAccountPlan = Bit.Core.Billing.AccountPlans.Entities.AccountPlan;
using EfAccountPlan = Bit.Infrastructure.EntityFramework.Billing.Models.AccountPlan;

namespace Bit.Infrastructure.EntityFramework.Billing.Repositories;

public class AccountPlanRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CoreAccountPlan, EfAccountPlan, Guid>(
        serviceScopeFactory, mapper, context => context.AccountPlans), IAccountPlanRepository
{
    public async Task<CoreAccountPlan?> GetByOrganizationIdAsync(Guid organizationId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.AccountPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.OrganizationId == organizationId);
        return Mapper.Map<CoreAccountPlan>(result);
    }

    public async Task<CoreAccountPlan?> GetByUserIdAsync(Guid userId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.AccountPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId);
        return Mapper.Map<CoreAccountPlan>(result);
    }

    public async Task<ICollection<CoreAccountPlan>> GetManyPersonalEndedBeforeAsync(DateTime date)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var results = await dbContext.AccountPlans
            .AsNoTracking()
            .Where(e => e.Type != AccountPlanType.Business && e.ValidUntil <= date)
            .ToListAsync();
        return Mapper.Map<List<CoreAccountPlan>>(results);
    }

    public async Task<ICollection<AccountPlanSource>> GetManySourcesByUserIdAsync(Guid userId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var ownPlan = await dbContext.AccountPlans
            .Where(p => p.UserId == userId)
            .Select(p => new AccountPlanSource
            {
                PlanId = p.Id,
                Type = p.Type,
                ValidUntil = p.ValidUntil,
                SuspendedDate = p.SuspendedDate,
            })
            .ToListAsync();

        var organizations = await (
            from ou in dbContext.OrganizationUsers
            join o in dbContext.Organizations on ou.OrganizationId equals o.Id
            join p in dbContext.AccountPlans on ou.OrganizationId equals p.OrganizationId into plans
            from p in plans.DefaultIfEmpty()
            where ou.UserId == userId && ou.Status == OrganizationUserStatusType.Confirmed && o.Enabled
            select new AccountPlanSource
            {
                OrganizationId = ou.OrganizationId,
                PlanId = p == null ? null : p.Id,
                Type = p == null ? null : p.Type,
                ValidUntil = p == null ? null : p.ValidUntil,
                SuspendedDate = p == null ? null : p.SuspendedDate,
            }).ToListAsync();

        return [.. ownPlan, .. organizations];
    }
}
