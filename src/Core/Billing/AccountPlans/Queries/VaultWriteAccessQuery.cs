using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;

namespace Bit.Core.Billing.AccountPlans.Queries;

public class VaultWriteAccessQuery(
    IAccountPlanRepository accountPlanRepository,
    TimeProvider timeProvider) : IVaultWriteAccessQuery
{
    public async Task<VaultWriteAccess> GetByUserIdAsync(Guid userId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var sources = await accountPlanRepository.GetManySourcesByUserIdAsync(userId);

        var organizations = sources
            .Where(s => s.OrganizationId.HasValue)
            .ToLookup(s => s.IsViewOnly(now), s => s.OrganizationId!.Value);

        return new VaultWriteAccess(
            sources.Count > 0 && sources.All(s => s.IsViewOnly(now)),
            organizations[true].ToHashSet(),
            organizations[false].ToHashSet());
    }

    public async Task<bool> IsOrganizationViewOnlyAsync(Guid organizationId)
    {
        var plan = await accountPlanRepository.GetByOrganizationIdAsync(organizationId);
        return plan?.GetState(timeProvider.GetUtcNow().UtcDateTime) == AccountPlanState.ViewOnly;
    }
}
