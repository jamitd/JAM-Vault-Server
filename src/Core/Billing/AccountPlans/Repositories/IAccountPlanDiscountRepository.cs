using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Billing.AccountPlans.Repositories;

public interface IAccountPlanDiscountRepository : IRepository<AccountPlanDiscount, Guid>
{
    Task<AccountPlanDiscount?> GetByAccountPlanIdAsync(Guid accountPlanId);
}
