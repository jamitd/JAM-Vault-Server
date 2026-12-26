using Bit.Core.Billing.AccountPlans.Models;

namespace Bit.Core.Billing.AccountPlans.Queries;

public interface IVaultWriteAccessQuery
{
    Task<VaultWriteAccess> GetByUserIdAsync(Guid userId);

    Task<bool> IsOrganizationViewOnlyAsync(Guid organizationId);
}
