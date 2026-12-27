using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Repositories;

namespace Bit.Core.Billing.AccountPlans.Repositories;

public interface IAccountPlanRepository : IRepository<AccountPlan, Guid>
{
    Task<AccountPlan?> GetByOrganizationIdAsync(Guid organizationId);
    Task<AccountPlan?> GetByUserIdAsync(Guid userId);

    /// <summary>
    /// Returns the user's own plan, if any, and every enabled organization the user is a confirmed member of.
    /// </summary>
    Task<ICollection<AccountPlanSource>> GetManySourcesByUserIdAsync(Guid userId);

    /// <summary>The individual and family plans whose paid period ended on or before the date.</summary>
    Task<ICollection<AccountPlan>> GetManyPersonalEndedBeforeAsync(DateTime date);
}
