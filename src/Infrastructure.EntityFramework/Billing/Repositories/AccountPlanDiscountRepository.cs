using AutoMapper;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoreAccountPlanDiscount = Bit.Core.Billing.AccountPlans.Entities.AccountPlanDiscount;
using EfAccountPlanDiscount = Bit.Infrastructure.EntityFramework.Billing.Models.AccountPlanDiscount;

namespace Bit.Infrastructure.EntityFramework.Billing.Repositories;

public class AccountPlanDiscountRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CoreAccountPlanDiscount, EfAccountPlanDiscount, Guid>(
        serviceScopeFactory, mapper, context => context.AccountPlanDiscounts), IAccountPlanDiscountRepository
{
    public async Task<CoreAccountPlanDiscount?> GetByAccountPlanIdAsync(Guid accountPlanId)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.AccountPlanDiscounts
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.AccountPlanId == accountPlanId);
        return Mapper.Map<CoreAccountPlanDiscount>(result);
    }
}
