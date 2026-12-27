using Bit.Core.AccountDeletion.Commands;
using Bit.Core.AccountDeletion.Entities;
using Bit.Core.AccountDeletion.Repositories;
using Bit.Core.AccountDeletion.Services;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.AccountDeletion;

[SutProviderCustomize]
public class DeleteDueAccountsCommandTests
{
    private static readonly DateTime _now = new(2028, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    [Theory, BitAutoData]
    public async Task Locked_IsDeletedWithoutAWarning_UnlessItWasUnlockedMeanwhile(Guid locked, Guid unlocked)
    {
        var sutProvider = Create();
        var locks = new[] { CreateLock(locked), CreateLock(unlocked) };
        var repository = sutProvider.GetDependency<IAccountLockRepository>();
        repository.GetManyDueAsync(_now).Returns(locks);
        repository.GetByUserIdAsync(locked).Returns(locks[0]);
        repository.GetByUserIdAsync(unlocked).Returns((AccountLock?)null);

        await sutProvider.Sut.DeleteAsync();

        var command = sutProvider.GetDependency<IDeleteUnusedAccountCommand>();
        await command.Received(1).DeleteAsync(locked);
        await command.DidNotReceive().DeleteAsync(unlocked);
    }

    [Theory, BitAutoData]
    public async Task Individual_FirstTime_IsWarnedAndNotDeleted(User user)
    {
        var sutProvider = Create();
        AddPlan(sutProvider, user, yearsAgo: 5);

        await sutProvider.Sut.DeleteAsync();

        await sutProvider.GetDependency<IAccountDeletionMailService>()
            .Received(1).SendIndividualWarningAsync(user.Email, _now.AddDays(60));
        await sutProvider.GetDependency<IScheduledDeletionRepository>().Received(1).UpsertAsync(
            Arg.Is<ScheduledDeletion>(r => r.UserId == user.Id && r.WarnedDays == 60 && r.WarnedDate == _now));
        await AssertNothingDeletedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Individual_WarnedAWeekAgo_IsDeleted(User user)
    {
        var sutProvider = Create(CreateRecord(user, lastWarning: _now.AddDays(-7)));
        AddPlan(sutProvider, user, yearsAgo: 2);

        await sutProvider.Sut.DeleteAsync();

        await sutProvider.GetDependency<IDeleteUnusedAccountCommand>().Received(1).DeleteAsync(user.Id);
    }

    [Theory, BitAutoData]
    public async Task Individual_LastWarningWasLessThanAWeekAgo_IsKept(User user)
    {
        var sutProvider = Create(CreateRecord(user, lastWarning: _now.AddDays(-6)));
        AddPlan(sutProvider, user, yearsAgo: 2);

        await sutProvider.Sut.DeleteAsync();

        await AssertNothingDeletedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Individual_RenewedAndEndedAgain_IsWarnedFromTheStart(User user)
    {
        var sutProvider = Create(CreateRecord(user, lastWarning: _now.AddDays(-7)));
        AddPlan(sutProvider, user, yearsAgo: 1);

        await sutProvider.Sut.DeleteAsync();

        await sutProvider.GetDependency<IAccountDeletionMailService>()
            .Received(1).SendIndividualWarningAsync(user.Email, Arg.Is<DateTime>(d => d > _now.AddDays(13)));
        await AssertNothingDeletedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Individual_AlsoInAnOrganization_IsKept_AndTheWarningsStartAgainLater(User user)
    {
        var record = CreateRecord(user, lastWarning: _now.AddDays(-7));
        var sutProvider = Create(record);
        AddPlan(sutProvider, user, yearsAgo: 2);
        sutProvider.GetDependency<IOrganizationUserRepository>().GetManyByUserAsync(user.Id).Returns([new OrganizationUser()]);

        await sutProvider.Sut.DeleteAsync();

        await sutProvider.GetDependency<IScheduledDeletionRepository>().Received(1).DeleteAsync(record);
        await sutProvider.GetDependency<IAccountDeletionMailService>()
            .DidNotReceiveWithAnyArgs().SendIndividualWarningAsync(default!, default);
        await AssertNothingDeletedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task Individual_Renewed_ForgetsTheWarnings(User user)
    {
        var record = CreateRecord(user, lastWarning: _now.AddDays(-7));
        var sutProvider = Create(record);

        await sutProvider.Sut.DeleteAsync();

        await sutProvider.GetDependency<IScheduledDeletionRepository>().Received(1).DeleteAsync(record);
        await AssertNothingDeletedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task EmailFails_DoesNotCountAsAWarning_AndTheOthersCarryOn(User first, User second)
    {
        var record = CreateRecord(first, lastWarning: null);
        var sutProvider = Create(record);
        AddPlan(sutProvider, first, yearsAgo: 2);
        var plans = new List<AccountPlan> { CreatePlan(first, 2), CreatePlan(second, 2) };
        sutProvider.GetDependency<IAccountPlanRepository>().GetManyPersonalEndedBeforeAsync(default)
            .ReturnsForAnyArgs(plans);
        sutProvider.GetDependency<IUserRepository>().GetByIdAsync(second.Id).Returns(second);
        sutProvider.GetDependency<IAccountDeletionMailService>().SendIndividualWarningAsync(first.Email, Arg.Any<DateTime>())
            .Returns(_ => throw new InvalidOperationException());

        await sutProvider.Sut.DeleteAsync();

        var repository = sutProvider.GetDependency<IScheduledDeletionRepository>();
        await repository.DidNotReceive().UpsertAsync(record);
        await repository.DidNotReceive().DeleteAsync(record);
        await repository.Received(1).UpsertAsync(Arg.Is<ScheduledDeletion>(r => r.UserId == second.Id));
        await AssertNothingDeletedAsync(sutProvider);
    }

    private static SutProvider<DeleteDueAccountsCommand> Create(params ScheduledDeletion[] records)
    {
        var sutProvider = new SutProvider<DeleteDueAccountsCommand>().WithFakeTimeProvider().Create();
        sutProvider.GetDependency<FakeTimeProvider>().SetUtcNow(_now);
        sutProvider.GetDependency<IScheduledDeletionRepository>().GetManyAsync().Returns(records);
        sutProvider.GetDependency<IAccountLockRepository>().GetManyDueAsync(default).ReturnsForAnyArgs([]);
        sutProvider.GetDependency<IPartnerBusinessRepository>().GetManyAsync().Returns([]);
        sutProvider.GetDependency<IPartnerBusinessRepository>().GetByOrganizationIdAsync(default)
            .ReturnsForAnyArgs((PartnerBusiness?)null);
        sutProvider.GetDependency<IAccountPlanRepository>().GetManyPersonalEndedBeforeAsync(default)
            .ReturnsForAnyArgs([]);
        sutProvider.GetDependency<IOrganizationUserRepository>().GetManyByUserAsync(default).ReturnsForAnyArgs([]);
        return sutProvider;
    }

    private static void AddPlan(SutProvider<DeleteDueAccountsCommand> sutProvider, User user, int yearsAgo)
    {
        sutProvider.GetDependency<IAccountPlanRepository>().GetManyPersonalEndedBeforeAsync(default)
            .ReturnsForAnyArgs([CreatePlan(user, yearsAgo)]);
        sutProvider.GetDependency<IUserRepository>().GetByIdAsync(user.Id).Returns(user);
    }

    private static AccountPlan CreatePlan(User user, int yearsAgo) => new()
    {
        Id = Guid.NewGuid(),
        UserId = user.Id,
        Type = AccountPlanType.Individual,
        ValidUntil = _now.AddYears(-yearsAgo),
    };

    private static AccountLock CreateLock(Guid userId) => new() { UserId = userId, DeletionDate = _now };

    private static ScheduledDeletion CreateRecord(User user, DateTime? lastWarning) => new()
    {
        UserId = user.Id,
        DeletionDate = _now.AddDays(lastWarning is null ? 6 : 0),
        WarnedDays = lastWarning is null ? 30 : 7,
        WarnedDate = lastWarning ?? _now.AddDays(-24),
    };

    private static Task AssertNothingDeletedAsync(SutProvider<DeleteDueAccountsCommand> sutProvider) =>
        sutProvider.GetDependency<IDeleteUnusedAccountCommand>().DidNotReceiveWithAnyArgs().DeleteAsync(default);
}
