using System.Net;
using Bit.Core.AccountDeletion.Commands;
using Bit.Core.AccountDeletion.Entities;
using Bit.Core.AccountDeletion.Repositories;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

public class DeleteDueAccountsTests(PartnerTestFactory factory) : PartnerTestBase(factory)
{
    private IUserRepository Users => _factory.GetService<IUserRepository>();
    private IOrganizationRepository Organizations => _factory.GetService<IOrganizationRepository>();

    [Fact]
    public async Task Leaver_IsDeletedWhenDue_AndCanStartAgain()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK);
        var user = (await Users.GetByEmailAsync(Email("alex")))!;

        await RunAsync();
        Assert.Equal("locked", State(await GetStaffAsync("stf_2")));

        var locks = _factory.GetService<IAccountLockRepository>();
        var accountLock = (await locks.GetByUserIdAsync(user.Id))!;
        accountLock.DeletionDate = DateTime.UtcNow.AddMinutes(-1);
        await locks.ReplaceAsync(accountLock);
        await SyncAsync();
        await TakeEventsAsync();
        await RunAsync();
        await SyncAsync();

        Assert.Null(await Users.GetByIdAsync(user.Id));
        Assert.Equal("deleted", State(await GetStaffAsync("stf_2")));
        Assert.Equal(["stf_2"], await TakeEventsAsync());

        await AssertErrorAsync("stf_2", Staff("alex"), HttpStatusCode.Conflict, "already_deleted");
        var again = Staff("alex");
        again["startAgain"] = true;
        Assert.Equal("invited", State(await PutStaffAsync("stf_2", again, HttpStatusCode.OK)));
    }

    [Fact]
    public async Task ClosedBusiness_IsWarnedTwice_ThenDeleted_AndCanStartAfresh()
    {
        var organizationId = await SetUpBusinessAsync();
        await PutStaffAsync("stf_1", Staff("owner", "owner"), HttpStatusCode.OK);
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        await CloseAsync(59);
        await RunAsync();
        Assert.Empty(Warnings("alex"));

        await CloseAsync(61);
        await RunAsync();
        await RunAsync();
        Assert.Single(Warnings("alex"));
        Assert.Single(Warnings("owner"));

        await ChangeRecordAsync(organizationId, r => r.DeletionDate = DateTime.UtcNow.AddDays(6));
        await RunAsync();
        Assert.Equal(2, Warnings("alex").Count());
        Assert.NotNull(await Organizations.GetByIdAsync(organizationId));

        await MakeDueAsync(organizationId);
        await CloseAsync(98);
        await RunAsync();

        Assert.Null(await Organizations.GetByIdAsync(organizationId));
        Assert.Null(await Users.GetByEmailAsync(Email("alex")));
        Assert.Null(await Users.GetByEmailAsync(Email("owner")));
        Assert.Equal("deleted", State(await GetStaffAsync("stf_2")));
        await SyncAsync();
        await RunAsync();
        Assert.Equal("deleted", State(await GetStaffAsync("stf_2")));

        var business = await PutBusinessAsync(Business(2), HttpStatusCode.OK);
        Assert.Equal("waiting_for_domain", (string?)business["vaultState"]);
        Assert.NotEqual(organizationId, await GetOrganizationIdAsync());
    }

    [Fact]
    public async Task ClosedBusiness_ComesBackWithoutSeats_ThenNamesItsFirstOwner_AndAddsPeopleBack()
    {
        var organizationId = await SetUpBusinessAsync();
        await PutStaffAsync("stf_1", Staff("owner", "owner"), HttpStatusCode.OK);
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        await PutStaffAsync("stf_3", Staff("boss", "admin"), HttpStatusCode.Accepted);
        await CloseAsync(70);
        await RunAsync();
        await MakeDueAsync(organizationId);
        await CloseAsync(98);
        await RunAsync();
        Assert.Equal("none", State(await GetStaffAsync("stf_3")));

        var returning = Business(2, seats: 0);
        returning.Remove("firstOwner");
        var business = await PutBusinessAsync(returning, HttpStatusCode.OK);
        Assert.Equal("none", (string?)business["vaultState"]);
        Assert.Equal("active", (string?)business["status"]);
        Assert.Equal(0, (int?)business["seatsUsed"]);

        returning = Business(3);
        returning["firstOwner"]!["workEmail"] = Email("chosen");
        business = await PutBusinessAsync(returning, HttpStatusCode.OK);
        Assert.Equal("waiting_for_domain", (string?)business["vaultState"]);
        await FinishSetupAsync("chosen");

        await AssertErrorAsync("stf_1", Staff("chosen", "owner"), HttpStatusCode.Conflict, "already_deleted");
        foreach (var (staffId, name, role, state) in new[]
        {
            ("stf_1", "chosen", "owner", "ready"), ("stf_2", "alex", "user", "invited"), ("stf_3", "boss", "user", "invited"),
        })
        {
            var again = Staff(name, role);
            again["startAgain"] = true;
            var saved = await PutStaffAsync(staffId, again, HttpStatusCode.OK);
            Assert.Equal(state, State(saved));
            Assert.Equal(role, (string?)saved["role"]);
        }
    }

    [Fact]
    public async Task ClosedBusiness_OpenedAgain_IsKept_AndForgetsTheWarning()
    {
        var organizationId = await SetUpBusinessAsync();
        await CloseAsync(70);
        await RunAsync();
        await MakeDueAsync(organizationId);
        await PutBusinessAsync(Business(2), HttpStatusCode.OK);
        await RunAsync();

        Assert.NotNull(await Organizations.GetByIdAsync(organizationId));
        Assert.NotNull(await Users.GetByEmailAsync(Email("owner")));
        Assert.DoesNotContain(await GetRecordsAsync(), r => r.OrganizationId == organizationId);
    }

    [Fact]
    public async Task UnpaidFamily_IsDeletedWithItsPeople_ButNotSomeoneWithTheirOwnPlan()
    {
        var family = await Organizations.CreateAsync(new Organization
        {
            Name = "The Examples",
            BillingEmail = Email("parent"),
            Plan = "Families",
            Enabled = true,
            Seats = 6,
        });
        foreach (var (name, type) in new[]
        {
            ("parent", OrganizationUserType.Owner), ("child", OrganizationUserType.User), ("aunt", OrganizationUserType.User),
        })
        {
            await _factory.LoginWithNewAccount(Email(name));
            await _factory.GetService<IOrganizationUserRepository>().CreateAsync(new OrganizationUser
            {
                OrganizationId = family.Id,
                UserId = (await Users.GetByEmailAsync(Email(name)))!.Id,
                Type = type,
                Status = OrganizationUserStatusType.Confirmed,
                CreationDate = DateTime.UtcNow.AddYears(-3),
            });
        }

        var aunt = (await Users.GetByEmailAsync(Email("aunt")))!;
        await SavePlanAsync(AccountPlanType.Individual, aunt.Id, DateTime.UtcNow.AddMonths(6));
        await SavePlanAsync(AccountPlanType.Family, family.Id, DateTime.UtcNow.AddYears(-2));

        await RunAsync();
        Assert.Single(Warnings("parent"));
        Assert.Single(Warnings("child"));
        Assert.NotNull(await Organizations.GetByIdAsync(family.Id));

        await MakeDueAsync(family.Id);
        await SavePlanAsync(AccountPlanType.Family, family.Id, DateTime.UtcNow.AddYears(-3));
        await RunAsync();

        Assert.Null(await Organizations.GetByIdAsync(family.Id));
        Assert.Null(await Users.GetByEmailAsync(Email("parent")));
        Assert.Null(await Users.GetByEmailAsync(Email("child")));
        Assert.NotNull(await Users.GetByIdAsync(aunt.Id));
        Assert.DoesNotContain(await GetRecordsAsync(), r => r.OrganizationId == family.Id);
    }

    private async Task RunAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IDeleteDueAccountsCommand>().DeleteAsync();
    }

    private async Task CloseAsync(int daysAgo)
    {
        var repository = _factory.GetService<IPartnerBusinessRepository>();
        var business = (await repository.GetByExternalIdAsync(_businessId))!;
        business.Status = PartnerBusinessStatus.Closed;
        business.ClosedDate = DateTime.UtcNow.AddDays(-daysAgo);
        await repository.ReplaceAsync(business);
    }

    private async Task<Guid> GetOrganizationIdAsync() =>
        (await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId))!.OrganizationId;

    private async Task SavePlanAsync(AccountPlanType type, Guid holderId, DateTime validUntil)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISaveAccountPlanCommand>().SaveAsync(
            new SaveAccountPlanRequest(type, holderId, validUntil, false));
    }

    private Task<ICollection<ScheduledDeletion>> GetRecordsAsync() =>
        _factory.GetService<IScheduledDeletionRepository>().GetManyAsync();

    private async Task ChangeRecordAsync(Guid organizationId, Action<ScheduledDeletion> change)
    {
        var record = (await GetRecordsAsync()).Single(r => r.OrganizationId == organizationId);
        change(record);
        await _factory.GetService<IScheduledDeletionRepository>().ReplaceAsync(record);
    }

    private Task MakeDueAsync(Guid organizationId) => ChangeRecordAsync(organizationId, record =>
    {
        record.DeletionDate = DateTime.UtcNow.AddMinutes(-1);
        record.WarnedDays = ScheduledDeletion.LastWarningDays;
        record.WarnedDate = DateTime.UtcNow.AddDays(-8);
    });

    private IEnumerable<string> Warnings(string name) => _factory.Mail
        .Where(m => m.ToEmails.Contains(Email(name)) && m.Subject.Contains("will be deleted on"))
        .Select(m => m.TextContent);
}
