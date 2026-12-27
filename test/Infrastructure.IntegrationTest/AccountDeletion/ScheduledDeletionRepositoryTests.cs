using Bit.Core.AccountDeletion.Entities;
using Bit.Core.AccountDeletion.Repositories;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Repositories;
using Bit.Infrastructure.IntegrationTest.AdminConsole;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.AccountDeletion;

public class ScheduledDeletionRepositoryTests
{
    private static readonly DateTime _date = new(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    [Theory, DatabaseData]
    public async Task Records_AreSaved_AndGoWithTheirHolder(IScheduledDeletionRepository repository,
        IOrganizationRepository organizationRepository, IUserRepository userRepository)
    {
        var organization = await organizationRepository.CreateTestOrganizationAsync();
        var user = await userRepository.CreateTestUserAsync();
        var forOrganization = await repository.CreateAsync(Create(organization.Id, null));
        var forUser = await repository.CreateAsync(Create(null, user.Id));

        forUser.DeletionDate = _date.AddDays(7);
        forUser.WarnedDays = 7;
        forUser.WarnedDate = _date;
        await repository.ReplaceAsync(forUser);

        var all = await repository.GetManyAsync();
        Assert.Equivalent(forUser, all.Single(r => r.UserId == user.Id), strict: true);
        Assert.Equivalent(forOrganization, all.Single(r => r.OrganizationId == organization.Id), strict: true);

        await organizationRepository.DeleteAsync(organization);
        await userRepository.DeleteAsync(user);
        all = await repository.GetManyAsync();
        Assert.DoesNotContain(all, r => r.Id == forUser.Id || r.Id == forOrganization.Id);
    }

    [Theory, DatabaseData]
    public async Task DueLocksAndEndedPersonalPlans_AreFound(IAccountLockRepository lockRepository,
        IAccountPlanRepository planRepository, IOrganizationRepository organizationRepository,
        IUserRepository userRepository)
    {
        var due = await userRepository.CreateTestUserAsync();
        var later = await userRepository.CreateTestUserAsync();
        var dueLock = await lockRepository.CreateAsync(CreateLock(due.Id, _date));
        var laterLock = await lockRepository.CreateAsync(CreateLock(later.Id, _date.AddSeconds(1)));
        var ended = await planRepository.CreateAsync(CreatePlan(AccountPlanType.Individual, null, due.Id, _date));
        var active = await planRepository.CreateAsync(
            CreatePlan(AccountPlanType.Individual, null, later.Id, _date.AddSeconds(1)));
        var family = await planRepository.CreateAsync(CreatePlan(
            AccountPlanType.Family, (await organizationRepository.CreateTestOrganizationAsync()).Id, null, _date));
        var business = await planRepository.CreateAsync(CreatePlan(
            AccountPlanType.Business, (await organizationRepository.CreateTestOrganizationAsync()).Id, null, _date));
        var endless = await planRepository.CreateAsync(CreatePlan(
            AccountPlanType.Family, (await organizationRepository.CreateTestOrganizationAsync()).Id, null, null));

        var locks = (await lockRepository.GetManyDueAsync(_date)).Select(l => l.Id).ToList();
        Assert.Contains(dueLock.Id, locks);
        Assert.DoesNotContain(laterLock.Id, locks);

        var plans = (await planRepository.GetManyPersonalEndedBeforeAsync(_date)).Select(p => p.Id).ToList();
        Assert.Contains(ended.Id, plans);
        Assert.Contains(family.Id, plans);
        Assert.DoesNotContain(active.Id, plans);
        Assert.DoesNotContain(business.Id, plans);
        Assert.DoesNotContain(endless.Id, plans);
    }

    private static ScheduledDeletion Create(Guid? organizationId, Guid? userId) => new()
    {
        OrganizationId = organizationId,
        UserId = userId,
        DeletionDate = _date.AddDays(60),
        CreationDate = _date,
        RevisionDate = _date,
    };

    private static AccountLock CreateLock(Guid userId, DateTime date) => new()
    {
        UserId = userId,
        OrganizationId = Guid.NewGuid(),
        DeletionDate = date,
        CreationDate = _date,
    };

    private static AccountPlan CreatePlan(
        AccountPlanType type, Guid? organizationId, Guid? userId, DateTime? validUntil) => new()
        {
            Type = type,
            OrganizationId = organizationId,
            UserId = userId,
            ValidUntil = validUntil,
            CreationDate = _date,
            RevisionDate = _date,
        };
}
