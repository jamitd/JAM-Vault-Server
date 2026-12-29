using System.Net;
using System.Text.Json.Nodes;
using Bit.Api.IntegrationTest.Helpers;
using Bit.Core.Auth.Repositories;
using Bit.Core.Enums;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

public class PartnerStaffControllerTests(PartnerTestFactory factory) : PartnerTestBase(factory)
{
    [Fact]
    public async Task Join_InvitesOnce_AndFollowsThePersonUntilTheyAreReady()
    {
        await SetUpBusinessAsync();

        var body = Staff("alex");
        var invited = await PutStaffAsync("stf_2", body, HttpStatusCode.OK);
        await PutStaffAsync("stf_2", body, HttpStatusCode.OK);

        Assert.Equal("invited", State(invited));
        Assert.Equal(Email("alex"), (string?)invited["workEmail"]);
        Assert.Equal("not_claimed", (string?)invited["familyVault"]!["state"]);
        Assert.Null(invited["pending"]);
        Assert.Null(invited["emailChange"]);
        Assert.Single(MailTo("alex"));

        await JoinAsync("alex", OrganizationUserStatusType.Accepted);
        Assert.Equal("waiting_for_admin", State(await GetStaffAsync("stf_2")));
        await SetStatusAsync("alex", OrganizationUserStatusType.Confirmed);
        Assert.Equal("ready", State(await GetStaffAsync("stf_2")));
    }

    [Fact]
    public async Task Join_AsAdmin_WaitsForAnOwner()
    {
        await SetUpBusinessAsync();

        var saved = await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);

        Assert.Equal("waiting_for_approval", State(saved));
        Assert.Equal("join", (string?)saved["pending"]!["change"]);
        Assert.Equal("admin_or_owner", (string?)saved["pending"]!["reason"]);
        Assert.Empty(MailTo("boss"));
        Assert.Null(await FindOrganizationUserAsync("boss"));
        Assert.Null(saved["role"]);
        Assert.True(saved.AsObject().ContainsKey("role"));
    }

    [Theory]
    [InlineData(OrganizationUserType.Admin, "admin")]
    [InlineData(OrganizationUserType.Custom, "custom")]
    public async Task RoleGivenByHand_IsReported_WithAnEvent(OrganizationUserType type, string expected)
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        await SyncAsync();
        await TakeEventsAsync();

        var organizationUser = (await FindOrganizationUserAsync("alex"))!;
        organizationUser.Type = type;
        await _factory.GetService<IOrganizationUserRepository>().ReplaceAsync(organizationUser);
        await SyncAsync();

        Assert.Equal(expected, (string?)(await GetStaffAsync("stf_2"))["role"]);
        Assert.Equal(["stf_2"], await TakeEventsAsync());
    }

    [Fact]
    public async Task Promotion_WaitsForAnOwner_AndKeepsThePresentRole()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");

        var saved = await PutStaffAsync("stf_2", Staff("alex", role: "owner"), HttpStatusCode.Accepted);

        Assert.Equal("role", (string?)saved["pending"]!["change"]);
        Assert.Equal("ready", State(saved));
        Assert.Equal("user", (string?)saved["role"]);
        Assert.Equal(OrganizationUserType.User, (await FindOrganizationUserAsync("alex"))!.Type);

        // Asking for the present role again takes the request back.
        Assert.Null((await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK))["pending"]);
    }

    [Fact]
    public async Task Leave_LocksTheAccountAndFreesTheSeat_AndUndoPutsItBack()
    {
        await SetUpBusinessAsync(seats: 2);
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");

        var left = await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK);

        Assert.Equal("locked", State(left));
        Assert.Equal("left", (string?)left["status"]);
        Assert.Equal("not_eligible", (string?)left["familyVault"]!["state"]);
        var user = await _factory.GetService<IUserRepository>().GetByEmailAsync(Email("alex"));
        Assert.NotNull(await _factory.GetService<IAccountLockRepository>().GetByUserIdAsync(user!.Id));

        await PutStaffAsync("stf_3", Staff("beth"), HttpStatusCode.OK);
        await AssertErrorAsync("stf_2", Staff("alex"), HttpStatusCode.Conflict, "seats_exceeded");
        await PutStaffAsync("stf_3", Leaver("beth"), HttpStatusCode.OK);

        Assert.Equal("ready", State(await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK)));
        Assert.Null(await _factory.GetService<IAccountLockRepository>().GetByUserIdAsync(user.Id));
    }

    [Fact]
    public async Task Leave_InTheFuture_ChangesNothingYet()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        var body = Leaver("alex");
        body["leavesAt"] = DateTime.UtcNow.AddDays(30).ToString("O");

        var saved = await PutStaffAsync("stf_2", body, HttpStatusCode.OK);

        Assert.Equal("ready", State(saved));
        Assert.Equal("left", (string?)saved["status"]);
        Assert.Equal("not_claimed", (string?)saved["familyVault"]!["state"]);
    }

    [Fact]
    public async Task Leave_BeforeAccepting_CancelsTheInvitation()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);

        Assert.Equal("none", State(await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK)));
        Assert.Null(await FindOrganizationUserAsync("alex"));
    }

    [Fact]
    public async Task WorkVaultOff_KeepsTheFamilyOffer()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        var body = Staff("alex");
        body["workVault"] = false;

        var saved = await PutStaffAsync("stf_2", body, HttpStatusCode.OK);

        Assert.Equal("locked", State(saved));
        Assert.Equal("not_claimed", (string?)saved["familyVault"]!["state"]);
    }

    [Fact]
    public async Task Leave_ManyAtOnce_TheRestWaitForAnOwner()
    {
        await SetUpBusinessAsync(seats: 40);
        for (var i = 0; i < 30; i++)
        {
            await PutStaffAsync($"stf_{i}", Staff($"person{i}"), HttpStatusCode.OK);
        }

        for (var i = 0; i < SavePartnerMemberCommand.BulkLimit; i++)
        {
            Assert.Equal("none", State(await PutStaffAsync($"stf_{i}", Leaver($"person{i}"), HttpStatusCode.OK)));
        }

        var sixth = await PutStaffAsync("stf_5", Leaver("person5"), HttpStatusCode.Accepted);
        Assert.Equal("left", (string?)sixth["pending"]!["change"]);
        Assert.Equal("bulk_limit", (string?)sixth["pending"]!["reason"]);
        Assert.Equal("active", (string?)sixth["status"]);
        Assert.Equal("invited", State(sixth));
    }

    [Fact]
    public async Task Leave_ManyDatesBroughtForward_TheRestWaitForAnOwner()
    {
        await SetUpBusinessAsync(seats: 40);
        for (var i = 0; i < 30; i++)
        {
            await PutStaffAsync($"stf_{i}", Staff($"person{i}"), HttpStatusCode.OK);
        }

        for (var i = 0; i <= SavePartnerMemberCommand.BulkLimit; i++)
        {
            await PlanLeavingAsync($"stf_{i}", $"person{i}", DateTime.UtcNow.AddDays(30));
        }

        for (var i = 0; i < SavePartnerMemberCommand.BulkLimit; i++)
        {
            Assert.Equal("none", State(await PutStaffAsync($"stf_{i}", Leaver($"person{i}"), HttpStatusCode.OK)));
        }

        var sixth = await PutStaffAsync("stf_5", Leaver("person5"), HttpStatusCode.Accepted);
        Assert.Equal("left", (string?)sixth["pending"]!["change"]);
        Assert.Equal("bulk_limit", (string?)sixth["pending"]!["reason"]);
        Assert.Equal("invited", State(sixth));
    }

    [Fact]
    public async Task Leave_WithADateAlready_OnlyWaitsWhenThePersonWouldLoseTheirVaultSooner()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        var date = DateTime.UtcNow.AddDays(30);
        await PlanLeavingAsync("stf_2", "alex", date);
        foreach (var (id, name) in new[] { ("stf_3", "beth"), ("stf_4", "cara") })
        {
            await PutStaffAsync(id, Staff(name), HttpStatusCode.OK);
            await PutStaffAsync(id, Leaver(name), HttpStatusCode.OK);
        }

        // The same date with another name, a later date, and a repeat of that request.
        var renamed = Leaver("alex", leavesAt: date);
        renamed["name"] = "Alex Renamed";
        Assert.Null((await PutStaffAsync("stf_2", renamed, HttpStatusCode.OK))["pending"]);
        var later = Leaver("alex", leavesAt: date.AddDays(1));
        Assert.Null((await PutStaffAsync("stf_2", later, HttpStatusCode.OK))["pending"]);
        Assert.Null((await PutStaffAsync("stf_2", later, HttpStatusCode.OK))["pending"]);

        var sooner = await PutStaffAsync("stf_2", Leaver("alex", leavesAt: date), HttpStatusCode.Accepted);
        Assert.Equal("left", (string?)sooner["pending"]!["change"]);
        Assert.Equal("ready", State(sooner));

        var withoutVault = Leaver("alex", leavesAt: date.AddDays(1));
        withoutVault["workVault"] = false;
        var turnedOff = await PutStaffAsync("stf_2", withoutVault, HttpStatusCode.Accepted);
        Assert.Equal("work_vault_off", (string?)turnedOff["pending"]!["change"]);
        Assert.Equal("ready", State(turnedOff));

        // Someone who has already gone has nothing more to lose.
        await PutStaffAsync("stf_3", Leaver("beth", leavesAt: DateTime.UtcNow.AddDays(-2)), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Owner_WithALeavingDate_CannotBeRemovedSoonerByThePortalAlone()
    {
        await SetUpBusinessAsync();
        await AddByHandAsync("second", OrganizationUserType.Owner);
        await PutStaffAsync("stf_2", Staff("second", role: "owner"), HttpStatusCode.OK);
        var date = DateTime.UtcNow.AddDays(30);
        await ChangeMemberAsync("stf_2", m =>
        {
            m.Status = PartnerMemberStatus.Left;
            m.LeavesAt = date;
        });

        var saved = await PutStaffAsync("stf_2", Leaver("second", role: "owner"), HttpStatusCode.Accepted);

        Assert.Equal("owner_removal", (string?)saved["pending"]!["reason"]);
        Assert.Equal("ready", State(saved));
    }

    /// <summary>Gives the person a leaving date, as if that had been done a few days ago.</summary>
    private async Task PlanLeavingAsync(string staffId, string name, DateTime date)
    {
        await PutStaffAsync(staffId, Leaver(name, leavesAt: date), HttpStatusCode.OK);
        await ChangeMemberAsync(staffId, m => m.RemovalDate = DateTime.UtcNow.AddDays(-3));
    }

    [Fact]
    public async Task Owner_CannotBeRemovedByThePortalAlone()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_1", Staff("owner", role: "owner"), HttpStatusCode.OK);
        await AssertErrorAsync("stf_1", Leaver("owner", role: "owner"), HttpStatusCode.Conflict, "last_owner");

        await AddByHandAsync("second", OrganizationUserType.Owner);
        var saved = await PutStaffAsync("stf_1", Leaver("owner", role: "owner"), HttpStatusCode.Accepted);

        Assert.Equal("owner_removal", (string?)saved["pending"]!["reason"]);
        Assert.Equal("ready", State(saved));
    }

    [Fact]
    public async Task EmailChange_AsksTheCurrentAddress_AndChangesNothingYet()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        var mailBefore = MailTo("alex").Count();

        var saved = await PutStaffAsync("stf_2", Staff("alexandra"), HttpStatusCode.OK);

        Assert.Equal("waiting_for_person", (string?)saved["emailChange"]);
        Assert.Equal(Email("alex"), (string?)saved["workEmail"]);
        Assert.Equal(mailBefore + 1, MailTo("alex").Count());
        Assert.Empty(MailTo("alexandra"));
        Assert.Null(await _factory.GetService<IUserRepository>().GetByEmailAsync(Email("alexandra")));
        // Nobody else can take the address in the meantime.
        await AssertErrorAsync("stf_3", Staff("alexandra"), HttpStatusCode.Conflict, "email_in_use");
    }

    [Fact]
    public async Task EmailChange_ForAnAdminMadeByHand_WaitsForAnOwnerAndSendsNothing()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        var organizationUser = (await FindOrganizationUserAsync("alex"))!;
        organizationUser.Type = OrganizationUserType.Admin;
        await _factory.GetService<IOrganizationUserRepository>().ReplaceAsync(organizationUser);
        var mailBefore = MailTo("alex").Count();

        var saved = await PutStaffAsync("stf_2", Staff("alexandra"), HttpStatusCode.Accepted);

        Assert.Equal("email", (string?)saved["pending"]!["change"]);
        Assert.Null(saved["emailChange"]);
        Assert.Equal(mailBefore, MailTo("alex").Count());
        Assert.Empty(MailTo("alexandra"));
    }

    [Fact]
    public async Task EmailChange_BeforeAccepting_MovesTheInvitation()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alxe"), HttpStatusCode.OK);

        var saved = await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);

        Assert.Equal("invited", State(saved));
        Assert.Equal(Email("alex"), (string?)saved["workEmail"]);
        Assert.Equal(2, MailTo("alxe").Count());
        Assert.Single(MailTo("alex"));
        Assert.Null(await FindOrganizationUserAsync("alxe"));
    }

    [Fact]
    public async Task SharedVaults_AddsAndTakesBackOnlyWhatThePortalGave()
    {
        var organizationId = await SetUpBusinessAsync();
        var marketing = await ShowSharedVaultAsync(organizationId, "Marketing");
        var finance = await ShowSharedVaultAsync(organizationId, "Finance");
        var hidden = await OrganizationTestHelpers.CreateCollectionAsync(_factory, organizationId, "encrypted");
        await PutStaffAsync("stf_2", Staff("alex", sharedVaults: [marketing]), HttpStatusCode.OK);
        await JoinAsync("alex");
        Assert.Equal([marketing], await GetAccessAsync("alex"));

        await AssertErrorAsync("stf_2", Staff("alex", sharedVaults: [hidden.Id]), HttpStatusCode.Conflict,
            "unknown_shared_vault");
        await PutStaffAsync("stf_2", Staff("alex", sharedVaults: [finance]), HttpStatusCode.OK);
        Assert.Equal([finance], await GetAccessAsync("alex"));

        await GiveByHandAsync("alex", marketing);
        await PutStaffAsync("stf_2", Staff("alex", sharedVaults: [marketing, finance]), HttpStatusCode.OK);
        var cleared = await PutStaffAsync("stf_2", Staff("alex", sharedVaults: []), HttpStatusCode.OK);
        Assert.Equal([marketing], await GetAccessAsync("alex"));
        Assert.Empty(cleared["workVault"]!["sharedVaultIds"]!.AsArray());

        var listed = JsonNode.Parse(await _client.GetStringAsync($"{BusinessUrl}/shared-vaults"))!;
        Assert.Equal(["Finance", "Marketing"], listed["sharedVaults"]!.AsArray().Select(v => (string?)v!["name"]));
    }

    [Fact]
    public async Task Students_NeedAccountRecovery_AndCannotBeAdmins()
    {
        await SetUpBusinessAsync(seats: 2, studentSeats: 1);
        var student = Staff("jo");
        student["type"] = "student";

        var saved = await PutStaffAsync("stu_1", student, HttpStatusCode.OK);
        Assert.Equal("waiting_for_approval", State(saved));
        Assert.Equal("not_eligible", (string?)saved["familyVault"]!["state"]);
        Assert.Empty(MailTo("jo"));

        var second = Staff("kim");
        second["type"] = "student";
        await AssertErrorAsync("stu_2", second, HttpStatusCode.Conflict, "student_seats_exceeded");
        var admin = Staff("jo", role: "admin");
        admin["type"] = "student";
        await AssertErrorAsync("stu_1", admin, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Fact]
    public async Task StudentLeaving_IsEmailedThirtyAndSevenDaysBefore_UnlessTheSchoolTurnsItOff()
    {
        await SetUpBusinessAsync(seats: 5, studentSeats: 5);
        foreach (var (id, name) in new[] { ("stu_1", "jo"), ("stu_2", "kim") })
        {
            await AddByHandAsync(name, OrganizationUserType.User);
            await PutStaffAsync(id, Student(name), HttpStatusCode.OK);
        }

        var quiet = Student("kim", DateTime.UtcNow.AddDays(20));
        quiet["leavingEmails"] = false;
        await PutStaffAsync("stu_2", quiet, HttpStatusCode.OK);
        await PutStaffAsync("stu_1", Student("jo", DateTime.UtcNow.AddDays(31)), HttpStatusCode.OK);
        await SyncAsync();
        Assert.Empty(LeavingMail("jo"));

        var date = DateTime.UtcNow.AddDays(20);
        await PutStaffAsync("stu_1", Student("jo", date), HttpStatusCode.OK);
        await SyncAsync();
        await SyncAsync();
        Assert.Single(LeavingMail("jo"));

        // The same date, seen two weeks later.
        await ChangeMemberAsync("stu_1", member =>
        {
            member.LeavesAt = DateTime.UtcNow.AddDays(6);
            member.LeavingEmailLeavesAt = member.LeavesAt;
        });
        await SyncAsync();
        await SyncAsync();
        Assert.Equal(2, LeavingMail("jo").Count());

        // Leaving the field out keeps the school's choice.
        await PutStaffAsync("stu_2", Student("kim", DateTime.UtcNow.AddDays(5)), HttpStatusCode.OK);
        await SyncAsync();
        Assert.Empty(LeavingMail("kim"));

        var staff = Staff("alex");
        staff["leavingEmails"] = false;
        await AssertErrorAsync("stf_9", staff, HttpStatusCode.BadRequest, "invalid_request");
    }

    private JsonObject Student(string name, DateTime? leavesAt = null)
    {
        var body = Staff(name);
        body["type"] = "student";
        if (leavesAt is not null)
        {
            body["status"] = "left";
            body["leavesAt"] = leavesAt.Value.ToString("O");
        }

        return body;
    }

    private IEnumerable<string> LeavingMail(string name) => _factory.Mail
        .Where(m => m.ToEmails.Contains(Email(name)) && m.Subject.StartsWith("Your school JAM Vault closes on"))
        .Select(m => m.TextContent);

    [Fact]
    public async Task Join_BeforeSetupIsFinished_WaitsAndTakesASeat()
    {
        await CreateBusinessAsync(seats: 2, studentSeats: 0);

        Assert.Equal("waiting_for_domain", State(await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK)));
        Assert.Empty(MailTo("alex"));
        // The other seat is for the first owner.
        await AssertErrorAsync("stf_3", Staff("beth"), HttpStatusCode.Conflict, "seats_exceeded");
    }

    [Fact]
    public async Task Put_RefusesWhatTheContractRulesOut()
    {
        await SetUpBusinessAsync();

        var elsewhere = Staff("alex");
        elsewhere["workEmail"] = "alex@elsewhere.example";
        var noRole = Staff("alex");
        noRole.Remove("role");
        var noDate = Leaver("alex");
        noDate.Remove("leavesAt");
        var unknownField = Staff("alex");
        unknownField["dateOfBirth"] = "2015-01-01";
        var numericRole = Staff("alex");
        numericRole["role"] = 2;
        foreach (var body in new[] { elsewhere, noRole, noDate, unknownField, numericRole })
        {
            await AssertErrorAsync("stf_2", body, HttpStatusCode.BadRequest, "invalid_request");
        }

        var response = await _client.PutAsJsonAsync("/partner/v1/businesses/biz_none/staff/stf_1", Staff("alex"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BusinessUrl}/staff/stf_2")).StatusCode);
        Assert.Empty(MailTo("alex"));
    }

    [Fact]
    public async Task Put_OldRevision_IsRefused()
    {
        await SetUpBusinessAsync();
        var body = Staff("alex");
        await PutStaffAsync("stf_2", body, HttpStatusCode.OK);

        var changed = Staff("alex");
        changed["revision"] = (long)body["revision"]!;
        changed["name"] = "Someone Else";

        await AssertErrorAsync("stf_2", changed, HttpStatusCode.Conflict, "stale_revision");
    }

    [Fact]
    public async Task List_IsPagedInOrder()
    {
        await CreateBusinessAsync(seats: 0, studentSeats: 0);
        for (var i = 0; i < 201; i++)
        {
            var body = Staff($"person{i}");
            body["workVault"] = false;
            await PutStaffAsync($"stf_{i:000}", body, HttpStatusCode.OK);
        }

        var first = JsonNode.Parse(await _client.GetStringAsync($"{BusinessUrl}/staff"))!;
        var second = JsonNode.Parse(await _client.GetStringAsync($"{BusinessUrl}/staff?cursor={first["nextCursor"]}"))!;

        Assert.Equal(200, first["staff"]!.AsArray().Count);
        Assert.Equal("stf_199", (string?)first["nextCursor"]);
        Assert.Equal("stf_200", (string?)Assert.Single(second["staff"]!.AsArray())!["staffId"]);
        Assert.Null(second["nextCursor"]);
    }

    [Fact]
    public async Task Sync_SendsInvitationsThatWaited_OnceTheOwnerHasFinishedSetup()
    {
        await CreateBusinessAsync(seats: 10, studentSeats: 0);
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await PutStaffAsync("stf_3", Staff("boss", role: "admin"), HttpStatusCode.OK);
        await FinishSetupAsync();
        Assert.Empty(MailTo("alex"));

        await SyncAsync();
        await SyncAsync();

        Assert.Single(MailTo("alex"));
        Assert.Equal("invited", State(await GetStaffAsync("stf_2")));
        Assert.Empty(MailTo("boss"));
        Assert.Equal("join", (string?)(await GetStaffAsync("stf_3"))["pending"]!["change"]);
    }

    [Fact]
    public async Task Sync_LocksALeaverWhenTheDateComes()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        var body = Leaver("alex");
        body["leavesAt"] = DateTime.UtcNow.AddDays(1).ToString("O");
        await PutStaffAsync("stf_2", body, HttpStatusCode.OK);
        await SyncAsync();
        Assert.Equal("ready", State(await GetStaffAsync("stf_2")));

        await ChangeMemberAsync("stf_2", m => m.LeavesAt = DateTime.UtcNow.AddMinutes(-1));
        await SyncAsync();

        var user = await _factory.GetService<IUserRepository>().GetByEmailAsync(Email("alex"));
        Assert.NotNull(await _factory.GetService<IAccountLockRepository>().GetByUserIdAsync(user!.Id));
        Assert.Equal("locked", State(await GetStaffAsync("stf_2")));
    }

    [Fact]
    public async Task Sync_TellsOwnersOnceAboutEverythingThatWaits()
    {
        await SetUpBusinessAsync();
        await SyncAsync();
        var before = MailTo("owner").Count();
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
        await PutBusinessAsync(Business(2, status: "closed"), HttpStatusCode.Accepted);

        await SyncAsync();
        await SyncAsync();

        Assert.Equal(before + 1, MailTo("owner").Count());
        var mail = _factory.Mail.Last(m => m.ToEmails.Contains(Email("owner")));
        Assert.Contains("Close the business.", mail.TextContent);
        Assert.Contains($"({Email("boss")}) would join as an admin.", mail.TextContent);
    }

    [Fact]
    public async Task Sync_DropsRequestsThatNobodyAnswered()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
        await PutBusinessAsync(Business(2, status: "closed"), HttpStatusCode.Accepted);
        await ChangeMemberAsync("stf_2", m => m.PendingExpirationDate = DateTime.UtcNow.AddMinutes(-1));
        var businesses = _factory.GetService<IPartnerBusinessRepository>();
        var business = (await businesses.GetByExternalIdAsync(_businessId))!;
        business.PendingExpirationDate = DateTime.UtcNow.AddMinutes(-1);
        await businesses.ReplaceAsync(business);

        await SyncAsync();
        await SyncAsync();

        var staff = await GetStaffAsync("stf_2");
        Assert.Null(staff["pending"]);
        Assert.Equal("none", State(staff));
        var saved = JsonNode.Parse(await _client.GetStringAsync(BusinessUrl))!;
        Assert.Null(saved["pending"]);
        Assert.Equal("active", (string?)saved["status"]);

        // Asking again starts a new request.
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Sync_DropsAnEmailChangeThatThePersonDidNotAnswer()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        var asked = await PutStaffAsync("stf_2", Staff("alexandra"), HttpStatusCode.OK);
        Assert.Equal("waiting_for_person", (string?)asked["emailChange"]);

        await ChangeMemberAsync("stf_2", m => m.NewEmailRequestedDate = DateTime.UtcNow.AddDays(-8));
        await SyncAsync();

        var staff = await GetStaffAsync("stf_2");
        Assert.Null(staff["emailChange"]);
        Assert.Equal(Email("alex"), (string?)staff["workEmail"]);
    }

    [Fact]
    public async Task Sync_QueuesAnEventOnlyWhenSomethingHasChanged()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await SyncAsync();
        Assert.Equal([null, "stf_2"], await TakeEventsAsync());
        await SyncAsync();
        Assert.Empty(await TakeEventsAsync());

        await JoinAsync("alex", OrganizationUserStatusType.Accepted);
        await SyncAsync();
        Assert.Equal(["stf_2"], await TakeEventsAsync());
    }

    [Fact]
    public async Task Business_CannotHaveFewerSeatsThanPeople_AndCountsStudentsApart()
    {
        var organizationId = await SetUpBusinessAsync(seats: 3, studentSeats: 2);
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        var student = Staff("pupil");
        student["type"] = "student";
        await PutStaffAsync("stf_3", student, HttpStatusCode.OK);

        var tooFewSeats = await PutBusinessAsync(Business(2, 1, 2), HttpStatusCode.Conflict);
        var tooFewStudents = await PutBusinessAsync(Business(2, 2, 0), HttpStatusCode.Conflict);
        var saved = await PutBusinessAsync(Business(2, 2, 1), HttpStatusCode.OK);

        Assert.Equal("seats_exceeded", (string?)tooFewSeats["error"]!["code"]);
        Assert.Equal("student_seats_exceeded", (string?)tooFewStudents["error"]!["code"]);
        Assert.Equal(2, (int?)saved["seatsUsed"]);
        Assert.Equal(1, (int?)saved["studentSeatsUsed"]);
        Assert.Equal(3, (await _factory.GetService<IOrganizationRepository>().GetByIdAsync(organizationId))!.Seats);
    }

    [Fact]
    public async Task Business_Closing_WaitsForAnOwner_AndCanBeTakenBack()
    {
        await SetUpBusinessAsync();

        var closing = await PutBusinessAsync(Business(2, status: "closed"), HttpStatusCode.Accepted);
        var sameAgain = await PutBusinessAsync(Business(3, status: "closed"), HttpStatusCode.Accepted);
        var takenBack = await PutBusinessAsync(Business(4), HttpStatusCode.OK);

        Assert.Equal("active", (string?)closing["status"]);
        Assert.Equal("ready", (string?)closing["vaultState"]);
        Assert.Equal("closed", (string?)closing["pending"]!["change"]);
        Assert.Equal("closing", (string?)closing["pending"]!["reason"]);
        Assert.EndsWith("/portal-approvals", (string?)closing["links"]!["approvals"]);
        Assert.Equal((DateTime)closing["pending"]!["expiresAt"]!, (DateTime)sameAgain["pending"]!["expiresAt"]!,
            TimeSpan.FromSeconds(1));
        Assert.Null(takenBack["pending"]);
    }

    [Fact]
    public async Task Business_Closing_WaitsEvenIfTheOrganizationIsDisabled()
    {
        var organizationId = await SetUpBusinessAsync();
        var organizationRepository = _factory.GetService<IOrganizationRepository>();
        var organization = (await organizationRepository.GetByIdAsync(organizationId))!;
        organization.Enabled = false;
        await organizationRepository.ReplaceAsync(organization);

        await PutBusinessAsync(Business(2, status: "closed"), HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Business_ClosingBeforeSetup_CancelsTheOwnersInvitation()
    {
        await CreateBusinessAsync(seats: 10, studentSeats: 0);
        await TrustDomainAsync();
        Assert.NotNull(await FindOrganizationUserAsync("owner"));

        var closed = await PutBusinessAsync(Business(2, status: "closed"), HttpStatusCode.OK);
        Assert.Equal("closed", (string?)closed["status"]);
        Assert.Null(await FindOrganizationUserAsync("owner"));

        await PutBusinessAsync(Business(3), HttpStatusCode.OK);
        Assert.NotNull(await FindOrganizationUserAsync("owner"));
    }

    [Fact]
    public async Task Business_NewDomainAfterSetup_WaitsForAnOwner_WhileTheRestHappens()
    {
        await SetUpBusinessAsync();
        var body = Business(2, seats: 12);
        body["emailDomains"] = new JsonArray(_domain, $"new.{_domain}");

        var saved = await PutBusinessAsync(body, HttpStatusCode.Accepted);

        Assert.Equal("domain", (string?)saved["pending"]!["change"]);
        Assert.Equal("new_domain", (string?)saved["pending"]!["reason"]);
        Assert.Equal(_domain, (string?)Assert.Single(saved["domains"]!.AsArray())!["name"]);
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        Assert.Equal(12, business!.Seats);
        Assert.Equal([$"new.{_domain}"], business.GetPendingDomains());

        var staff = Staff("alex");
        staff["workEmail"] = $"alex@new.{_domain}";
        await AssertErrorAsync("stf_2", staff, HttpStatusCode.BadRequest, "invalid_request");
    }

    [Fact]
    public async Task Business_DomainOfSomeoneWaiting_CannotBeRemoved()
    {
        await CreateBusinessAsync(seats: 10, studentSeats: 0);
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        var body = Business(2);
        body["emailDomains"] = new JsonArray($"new.{_domain}");
        body["firstOwner"]!["workEmail"] = $"owner@new.{_domain}";

        var refused = await PutBusinessAsync(body, HttpStatusCode.Conflict);

        Assert.Equal("domain_has_accounts", (string?)refused["error"]!["code"]);
    }

    [Fact]
    public async Task Business_SuspendedAndActiveAgain_EmailsTheOwners()
    {
        await SetUpBusinessAsync();
        var before = MailTo("owner").Count();

        var suspended = await PutBusinessAsync(Business(2, status: "suspended"), HttpStatusCode.OK);
        Assert.Equal("view_only", (string?)suspended["vaultState"]);
        Assert.Equal(before + 1, MailTo("owner").Count());

        await PutBusinessAsync(Business(3), HttpStatusCode.OK);
        await PutBusinessAsync(Business(4), HttpStatusCode.OK);
        Assert.Equal(before + 2, MailTo("owner").Count());
    }
}
