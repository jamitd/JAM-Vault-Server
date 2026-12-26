using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Platform.Push;
using Bit.Core.Repositories;

namespace Bit.Core.Billing.AccountPlans.Commands;

public class SaveAccountPlanCommand(
    IAccountPlanRepository accountPlanRepository,
    IOrganizationRepository organizationRepository,
    IUserRepository userRepository,
    IPushNotificationService pushNotificationService,
    TimeProvider timeProvider) : ISaveAccountPlanCommand
{
    private const short _individualStorageGb = 1;

    public async Task<CommandResult<AccountPlan>> SaveAsync(SaveAccountPlanRequest request)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (request.Type != AccountPlanType.Individual)
        {
            if (await organizationRepository.GetByIdAsync(request.HolderId) is null)
            {
                return new AccountPlanHolderNotFound();
            }

            var organizationPlan = await accountPlanRepository.GetByOrganizationIdAsync(request.HolderId)
                ?? new AccountPlan { OrganizationId = request.HolderId, CreationDate = now };
            return await SavePlanAsync(organizationPlan, request, now);
        }

        var user = await userRepository.GetByIdAsync(request.HolderId);
        if (user is null)
        {
            return new AccountPlanHolderNotFound();
        }

        var userPlan = await accountPlanRepository.GetByUserIdAsync(user.Id)
            ?? new AccountPlan { UserId = user.Id, CreationDate = now };

        // The plan is saved first because the license check removes premium from users who have no plan.
        await SavePlanAsync(userPlan, request, now);
        await GrantPremiumAsync(user, now);
        return userPlan;
    }

    private async Task<AccountPlan> SavePlanAsync(AccountPlan plan, SaveAccountPlanRequest request, DateTime now)
    {
        plan.Type = request.Type;
        plan.ValidUntil = request.ValidUntil;
        plan.SuspendedDate = request.Suspended ? plan.SuspendedDate ?? now : null;
        plan.RevisionDate = now;
        await accountPlanRepository.UpsertAsync(plan);
        return plan;
    }

    // Premium stays on while a plan is view-only, so that everything in the vault can still be read and exported.
    private async Task GrantPremiumAsync(User user, DateTime now)
    {
        if (user.Premium)
        {
            return;
        }

        user.Premium = true;
        user.PremiumExpirationDate = null;
        user.MaxStorageGb ??= _individualStorageGb;
        user.RevisionDate = user.AccountRevisionDate = now;
        await userRepository.ReplaceAsync(user);
        await pushNotificationService.PushSyncVaultAsync(user.Id);
    }
}
