using Bit.Core.AccountDeletion.Entities;
using Bit.Core.AccountDeletion.Repositories;
using Bit.Core.AccountDeletion.Services;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations.Interfaces;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Enums;
using Bit.Core.Partner;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Utilities;
using Microsoft.Extensions.Logging;

namespace Bit.Core.AccountDeletion.Commands;

public interface IDeleteDueAccountsCommand
{
    /// <summary>
    /// Deletes work accounts that have been locked for long enough, businesses that have been closed for long enough
    /// and personal plans that nobody has paid for in a long time. All but the first are warned by email before.
    /// </summary>
    Task DeleteAsync();
}

public class DeleteDueAccountsCommand(
    IScheduledDeletionRepository scheduledDeletionRepository,
    IAccountLockRepository accountLockRepository,
    IAccountPlanRepository accountPlanRepository,
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository,
    IPartnerContextQuery partnerContextQuery,
    PartnerBusinessLock partnerBusinessLock,
    IUserRepository userRepository,
    IOrganizationRepository organizationRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDeleteCommand organizationDeleteCommand,
    IDeleteUnusedAccountCommand deleteUnusedAccountCommand,
    IAccountDeletionMailService mailService,
    TimeProvider timeProvider,
    ILogger<DeleteDueAccountsCommand> logger) : IDeleteDueAccountsCommand
{
    private static readonly int[] _businessWarningDays = [30, ScheduledDeletion.LastWarningDays];
    private static readonly int[] _planWarningDays = [60, 30, ScheduledDeletion.LastWarningDays];

    public async Task DeleteAsync()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await DeleteLockedAccountsAsync(now);

        var schedule = new Schedule(await scheduledDeletionRepository.GetManyAsync(), now);
        await DeleteClosedBusinessesAsync(schedule);
        await DeleteUnpaidPlansAsync(schedule);

        // Whatever is left has been renewed or reopened, so if it ends again the warnings start from the beginning.
        foreach (var record in schedule.GetUnused())
        {
            await scheduledDeletionRepository.DeleteAsync(record);
        }
    }

    private async Task DeleteLockedAccountsAsync(DateTime now)
    {
        foreach (var accountLock in await accountLockRepository.GetManyDueAsync(now))
        {
            await TryAsync("locked account", accountLock.UserId, () => DeleteLockedAccountAsync(accountLock, now));
        }
    }

    private async Task DeleteLockedAccountAsync(AccountLock accountLock, DateTime now)
    {
        var business = await partnerBusinessRepository.GetByOrganizationIdAsync(accountLock.OrganizationId);
        using var _ = business is null ? null : await partnerBusinessLock.AcquireAsync(business.ExternalId);

        // The portal may have taken the person back in the meantime.
        var current = await accountLockRepository.GetByUserIdAsync(accountLock.UserId);
        if (current?.DeletionDate <= now)
        {
            await deleteUnusedAccountCommand.DeleteAsync(accountLock.UserId);
        }
    }

    private async Task DeleteClosedBusinessesAsync(Schedule schedule)
    {
        var closedBefore = schedule.Now.AddDays(_businessWarningDays.Max() - PartnerBusiness.DaysUntilDeletion);
        foreach (var business in await partnerBusinessRepository.GetManyAsync())
        {
            if (business.ClosedDate <= closedBefore)
            {
                schedule.Keep(business.OrganizationId);
                await TryAsync("closed business", business.Id,
                    () => DeleteClosedBusinessAsync(schedule, business.ExternalId, closedBefore));
            }
        }
    }

    private async Task DeleteClosedBusinessAsync(Schedule schedule, string externalId, DateTime closedBefore)
    {
        using var _ = await partnerBusinessLock.AcquireAsync(externalId);

        var business = (await partnerBusinessRepository.GetByExternalIdAsync(externalId))!;
        if (business.Status != PartnerBusinessStatus.Closed || !(business.ClosedDate <= closedBefore))
        {
            return;
        }

        var context = await partnerContextQuery.GetAsync(business);
        if (context.Organization is not { } organization)
        {
            return;
        }

        var isDue = await WarnOrCheckAsync(
            schedule,
            new ScheduledDeletion { OrganizationId = organization.Id },
            business.ClosedDate.Value.AddDays(PartnerBusiness.DaysUntilDeletion),
            _businessWarningDays,
            date => mailService.SendBusinessWarningAsync(
                [.. context.OrganizationUsers.Values
                    .Where(u => u.UserId is not null && u.Status != OrganizationUserStatusType.Revoked)
                    .Select(u => u.Email)],
                business.Name, date));
        if (!isDue)
        {
            return;
        }

        // This is what tells the portal that their work vaults have been deleted.
        foreach (var member in context.Members.Where(m => m.LockedDate is null))
        {
            if (member.OrganizationUserId is not null)
            {
                member.LockedDate = schedule.Now;
            }
            else
            {
                // Someone who was never invited would otherwise hold a seat when the business comes back.
                member.WorkVault = false;
            }

            member.RoleApproved = false;
            member.SharedVaults = "[]";
            member.ClearPending();
            member.ClearNewEmail();
            member.RevisionDate = schedule.Now;
            await partnerMemberRepository.ReplaceAsync(member);
        }

        // Anyone else in it only loses their membership, because their account is not the business's.
        foreach (var claimed in await organizationUserRepository.GetManyByOrganizationWithClaimedDomainsAsync(organization.Id))
        {
            await deleteUnusedAccountCommand.DeleteAsync(claimed.UserId!.Value, organization.Id);
        }

        await organizationDeleteCommand.DeleteAsync(organization);

        // If the business ever comes back it starts afresh, so nothing of the old one may be found under the same ID.
        business.OrganizationId = CoreHelpers.GenerateComb();
        business.RevisionDate = schedule.Now;
        await partnerBusinessRepository.ReplaceAsync(business);
    }

    private async Task DeleteUnpaidPlansAsync(Schedule schedule)
    {
        var plans = await accountPlanRepository.GetManyPersonalEndedBeforeAsync(
            AccountPlan.GetLatestEndForDeletion(schedule.Now.AddDays(_planWarningDays.Max())));
        foreach (var plan in plans)
        {
            schedule.Keep((plan.OrganizationId ?? plan.UserId)!.Value);
            await TryAsync("unpaid plan", plan.Id, () => plan.OrganizationId is { } familyId
                ? DeleteFamilyAsync(schedule, plan, familyId)
                : DeleteIndividualAsync(schedule, plan, plan.UserId!.Value));
        }
    }

    private async Task DeleteIndividualAsync(Schedule schedule, AccountPlan plan, Guid userId)
    {
        // Someone who is also in a family or a business still has a vault through that.
        if ((await organizationUserRepository.GetManyByUserAsync(userId)).Count > 0)
        {
            schedule.Release(userId);
            return;
        }

        var user = (await userRepository.GetByIdAsync(userId))!;
        if (await WarnOrCheckAsync(schedule, new ScheduledDeletion { UserId = userId }, plan.GetDeletionDate()!.Value,
            _planWarningDays, date => mailService.SendIndividualWarningAsync(user.Email, date)))
        {
            await deleteUnusedAccountCommand.DeleteAsync(userId);
        }
    }

    private async Task DeleteFamilyAsync(Schedule schedule, AccountPlan plan, Guid familyId)
    {
        var people = await organizationUserRepository.GetManyDetailsByOrganizationAsync(familyId);
        if (!await WarnOrCheckAsync(schedule, new ScheduledDeletion { OrganizationId = familyId },
            plan.GetDeletionDate()!.Value, _planWarningDays,
            date => mailService.SendFamilyWarningAsync([.. people.Select(p => p.Email)], date)))
        {
            return;
        }

        var warnedDate = schedule.Get(familyId)!.WarnedDate;
        foreach (var membership in await organizationUserRepository.GetManyByOrganizationAsync(familyId, null))
        {
            if (membership.UserId is { } userId && membership.CreationDate < warnedDate &&
                await HasNothingElseAsync(userId))
            {
                await deleteUnusedAccountCommand.DeleteAsync(userId, familyId);
            }
        }

        // This comes last, so that a failure before it is tried again.
        await organizationDeleteCommand.DeleteAsync((await organizationRepository.GetByIdAsync(familyId))!);
    }

    private async Task<bool> HasNothingElseAsync(Guid userId) =>
        await accountPlanRepository.GetByUserIdAsync(userId) is null &&
        (await organizationUserRepository.GetManyByUserAsync(userId)).Count == 1;

    /// <summary>Sends the warning that is due, if any.</summary>
    /// <returns>Whether every warning has been given in good time and the deletion date has come.</returns>
    private async Task<bool> WarnOrCheckAsync(Schedule schedule, ScheduledDeletion newRecord, DateTime earliestDate,
        IReadOnlyList<int> warningDays, Func<DateTime, Task> sendWarningAsync)
    {
        var record = schedule.Get((newRecord.OrganizationId ?? newRecord.UserId)!.Value);
        if (record is null)
        {
            record = newRecord;
            record.CreationDate = schedule.Now;
            record.Start(earliestDate, warningDays, schedule.Now);
        }
        else if (record.DeletionDate < earliestDate)
        {
            // It was renewed or reopened and has ended again since the last time this ran.
            record.Start(earliestDate, warningDays, schedule.Now);
        }

        if (record.GetWarningDue(warningDays, schedule.Now) is { } days)
        {
            record.SetWarned(days, schedule.Now);

            // Saved afterwards, so that a failure sends a warning twice instead of not at all.
            await sendWarningAsync(record.DeletionDate);
            await scheduledDeletionRepository.UpsertAsync(record);
            return false;
        }

        return record.IsDue(schedule.Now);
    }

    private async Task TryAsync(string what, Guid id, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            // One must not hold up the others, and it is tried again the next time.
            logger.LogError(exception, "Deleting {What} {Id} on time failed.", what, id);
        }
    }

    private sealed class Schedule(IEnumerable<ScheduledDeletion> records, DateTime now)
    {
        private readonly Dictionary<Guid, ScheduledDeletion> _records =
            records.ToDictionary(r => (r.OrganizationId ?? r.UserId)!.Value);
        private readonly HashSet<Guid> _kept = [];

        public DateTime Now => now;

        public ScheduledDeletion? Get(Guid holderId) => _records.GetValueOrDefault(holderId);

        public void Keep(Guid holderId) => _kept.Add(holderId);

        public void Release(Guid holderId) => _kept.Remove(holderId);

        public IEnumerable<ScheduledDeletion> GetUnused() =>
            _records.Where(r => !_kept.Contains(r.Key)).Select(r => r.Value);
    }
}
