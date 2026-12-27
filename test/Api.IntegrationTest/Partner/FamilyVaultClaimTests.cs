using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

public partial class FamilyVaultClaimTests(PartnerTestFactory factory) : PartnerTestBase(factory)
{
    private readonly string _personalEmail = $"{Guid.NewGuid():N}@personal.example";

    [Fact]
    public async Task Claim_NewVault_IsFree_AndThePortalOnlyLearnsThatItExists()
    {
        await SetUpWithAlexAsync();
        await InviteAsync(HttpStatusCode.Accepted);
        var token = GetToken(Email("alex"));

        var details = await PostAsync("details", token, HttpStatusCode.OK);
        Assert.Equal("Example Ltd", (string?)details["businessName"]);
        Assert.True((bool)details["isFree"]!);
        Assert.False((bool)details["emailSent"]!);

        await StartAsync(token, Email("private"), HttpStatusCode.BadRequest);
        await StartAsync(token, _personalEmail.ToUpperInvariant(), HttpStatusCode.OK);
        Assert.Single(PersonalMail());
        Assert.Equal("not_claimed", await GetFamilyStateAsync());

        var familyId = (await GetClaimAsync())!.OrganizationId!.Value;
        await FinishFamilyAsync(familyId);
        await PostAsync("details", token, HttpStatusCode.BadRequest);
        await TakeEventsAsync();
        await SyncAsync();

        Assert.Equal("claimed", await GetFamilyStateAsync());
        Assert.Equal(["stf_2"], await TakeEventsAsync());
        var staff = (await GetStaffAsync("stf_2")).ToJsonString();
        Assert.DoesNotContain("personal", staff);
        Assert.DoesNotContain(familyId.ToString(), staff);
        await AssertTermsAsync(familyId, null, 100, AccountPlanDiscountSource.BusinessOffer);

        // Asking again gives the portal the same answer, and nobody a second free vault.
        await InviteAsync(HttpStatusCode.Accepted);
        Assert.Empty(TokenPattern().Matches(LastMail(Email("alex"))));
    }

    [Fact]
    public async Task Start_AnotherAddress_CancelsTheFirst_AndIsLimited()
    {
        await SetUpWithAlexAsync();
        await InviteAsync(HttpStatusCode.Accepted);
        var token = GetToken(Email("alex"));

        await StartAsync(token, $"typo-{_personalEmail}", HttpStatusCode.OK);
        var first = (await GetClaimAsync())!.OrganizationId!.Value;
        for (var i = 0; i < 4; i++)
        {
            await StartAsync(token, _personalEmail, HttpStatusCode.OK);
        }

        Assert.Null(await _factory.GetService<IOrganizationRepository>().GetByIdAsync(first));
        await StartAsync(token, _personalEmail, HttpStatusCode.BadRequest);
        Assert.Equal(4, PersonalMail().Count());
    }

    [Fact]
    public async Task Invite_IsLimitedToThreeADay_AndANewLinkReplacesTheLast()
    {
        await SetUpWithAlexAsync();
        await InviteAsync(HttpStatusCode.Accepted);
        var first = GetToken(Email("alex"));
        await InviteAsync(HttpStatusCode.Accepted);
        await PostAsync("details", first, HttpStatusCode.BadRequest);
        await PostAsync("details", GetToken(Email("alex")), HttpStatusCode.OK);
        await InviteAsync(HttpStatusCode.Accepted);
        await InviteAsync(HttpStatusCode.TooManyRequests, "rate_limited");
        await PostAsync("details", "nonsense", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Invite_PersonWithoutAnOffer_IsRefused()
    {
        await SetUpBusinessAsync();
        await InviteAsync(HttpStatusCode.NotFound, "not_found");

        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK);
        await InviteAsync(HttpStatusCode.Conflict, "not_eligible");

        var withoutOffer = Business(2);
        withoutOffer["familyOffer"] = "none";
        await PutBusinessAsync(withoutOffer, HttpStatusCode.OK);
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await InviteAsync(HttpStatusCode.Conflict, "not_eligible");
    }

    [Fact]
    public async Task Leave_GivesSixtyDaysAndTellsOnlyThePersonalAddress_AndComingBackPutsTheOfferBack()
    {
        var familyId = await SetUpWithClaimedVaultAsync();
        var workMail = MailTo("alex").Count();

        await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK);
        await SyncAsync();
        await SyncAsync();

        Assert.Equal("not_eligible", await GetFamilyStateAsync());
        await AssertTermsAsync(familyId, 60, 25, AccountPlanDiscountSource.BusinessLeaver);
        var mail = Assert.Single(PersonalMail(), m => m.Contains("no longer comes with your job"));
        Assert.Contains("22.49", mail);
        Assert.DoesNotContain("Example Ltd", mail);
        Assert.Equal(workMail, MailTo("alex").Count());

        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await SyncAsync();
        Assert.Equal("claimed", await GetFamilyStateAsync());
        await AssertTermsAsync(familyId, null, 100, AccountPlanDiscountSource.BusinessOffer);
    }

    [Fact]
    public async Task Leave_AfterSixtyDays_ForgetsTheLink_AndTheSameVaultCanBeClaimedAgain()
    {
        var familyId = await SetUpWithClaimedVaultAsync();
        await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK);
        await SyncAsync();
        await ChangeClaimAsync(claim => claim.EndedDate = DateTime.UtcNow.AddDays(-61));
        await SyncAsync();
        Assert.Null(await GetClaimAsync());
        Assert.NotNull(await _factory.GetService<IOrganizationRepository>().GetByIdAsync(familyId));

        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        Assert.Equal("not_claimed", await GetFamilyStateAsync());
        await InviteAsync(HttpStatusCode.Accepted);
        var workToken = GetToken(Email("alex"));
        await StartAsync(workToken, _personalEmail, HttpStatusCode.OK);
        Assert.Equal("not_claimed", await GetFamilyStateAsync());

        // The link to the work address must not do what the one to the personal address does.
        await PostAsync("use-existing", workToken, HttpStatusCode.BadRequest);
        var personalToken = GetToken(_personalEmail);
        await StartAsync(personalToken, _personalEmail, HttpStatusCode.BadRequest);
        await PostAsync("use-existing", personalToken, HttpStatusCode.OK);
        await PostAsync("use-existing", personalToken, HttpStatusCode.BadRequest);
        await SyncAsync();

        Assert.Equal("claimed", await GetFamilyStateAsync());
        await AssertTermsAsync(familyId, null, 100, AccountPlanDiscountSource.BusinessOffer);
    }

    [Fact]
    public async Task UseExisting_PaidVault_KeepsWhatWasPaidFor_WhenThePersonLeaves()
    {
        await SetUpWithAlexAsync();
        var familyId = await CreateFamilyAsync(DateTime.UtcNow.AddDays(100));
        await InviteAsync(HttpStatusCode.Accepted);
        await StartAsync(GetToken(Email("alex")), _personalEmail, HttpStatusCode.OK);
        await PostAsync("use-existing", GetToken(_personalEmail), HttpStatusCode.OK);
        await SyncAsync();
        await AssertTermsAsync(familyId, null, 100, AccountPlanDiscountSource.BusinessOffer);

        await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK);
        await SyncAsync();

        await AssertTermsAsync(familyId, 160, 25, AccountPlanDiscountSource.BusinessLeaver);
        Assert.Single(PersonalMail(), m => m.Contains("We have added 60 free days"));
    }

    [Fact]
    public async Task UseExisting_VaultWithAnotherOffer_IsRefused()
    {
        await SetUpWithClaimedVaultAsync();
        await PutStaffAsync("stf_3", Staff("robin"), HttpStatusCode.OK);
        await InviteAsync(HttpStatusCode.Accepted, staffId: "stf_3");
        await StartAsync(GetToken(Email("robin")), _personalEmail, HttpStatusCode.OK);

        await PostAsync("use-existing", GetToken(_personalEmail), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OfferBecomesHalfPrice_StaysFreeForSixtyDays_AndClosingGivesLeaverTerms()
    {
        var familyId = await SetUpWithClaimedVaultAsync();
        var business = Business(2);
        business["familyOffer"] = "half_price";
        await PutBusinessAsync(business, HttpStatusCode.OK);
        await SyncAsync();

        Assert.Equal("claimed", await GetFamilyStateAsync());
        await AssertTermsAsync(familyId, 60, 50, AccountPlanDiscountSource.BusinessOffer);
        Assert.Single(PersonalMail(), m => m.Contains("14.99"));

        var suspended = Business(3, status: "suspended");
        suspended["familyOffer"] = "half_price";
        await PutBusinessAsync(suspended, HttpStatusCode.OK);
        await SyncAsync();
        await AssertTermsAsync(familyId, 60, 50, AccountPlanDiscountSource.BusinessOffer);
    }

    [Fact]
    public async Task UnfinishedClaim_IsRemovedWhenThePersonLeaves_AndADeletedVaultCanBeClaimedAgain()
    {
        await SetUpWithAlexAsync();
        await InviteAsync(HttpStatusCode.Accepted);
        await StartAsync(GetToken(Email("alex")), _personalEmail, HttpStatusCode.OK);
        var organizations = _factory.GetService<IOrganizationRepository>();
        var unfinished = (await GetClaimAsync())!.OrganizationId!.Value;
        await SyncAsync();
        Assert.NotNull(await organizations.GetByIdAsync(unfinished));

        await PutStaffAsync("stf_2", Leaver("alex"), HttpStatusCode.OK);
        await SyncAsync();
        Assert.Null(await organizations.GetByIdAsync(unfinished));
        Assert.Null(await GetClaimAsync());

        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        var familyId = await ClaimAsync();
        await organizations.DeleteAsync((await organizations.GetByIdAsync(familyId))!);
        await SyncAsync();
        Assert.Equal("not_claimed", await GetFamilyStateAsync());
    }

    private async Task SetUpWithAlexAsync()
    {
        await SetUpBusinessAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        await SyncAsync();
    }

    private async Task<Guid> SetUpWithClaimedVaultAsync()
    {
        await SetUpWithAlexAsync();
        return await ClaimAsync();
    }

    private async Task<Guid> ClaimAsync()
    {
        await InviteAsync(HttpStatusCode.Accepted);
        await StartAsync(GetToken(Email("alex")), _personalEmail, HttpStatusCode.OK);
        var familyId = (await GetClaimAsync())!.OrganizationId!.Value;
        await FinishFamilyAsync(familyId);
        await SyncAsync();
        Assert.Equal("claimed", await GetFamilyStateAsync());
        return familyId;
    }

    /// <summary>Does what accepting the owner's invitation, and creating the keys, would do.</summary>
    private async Task FinishFamilyAsync(Guid familyId)
    {
        var users = _factory.GetService<IUserRepository>();
        if (await users.GetByEmailAsync(_personalEmail) is null)
        {
            await _factory.LoginWithNewAccount(_personalEmail);
        }

        var memberships = _factory.GetService<IOrganizationUserRepository>();
        var owner = Assert.Single(await memberships.GetManyByOrganizationAsync(familyId, OrganizationUserType.Owner));
        Assert.Equal(_personalEmail, owner.Email);
        owner.UserId = (await users.GetByEmailAsync(_personalEmail))!.Id;
        owner.Email = null;
        owner.Key = "key";
        owner.Status = OrganizationUserStatusType.Confirmed;
        await memberships.ReplaceAsync(owner);

        var organizations = _factory.GetService<IOrganizationRepository>();
        var family = (await organizations.GetByIdAsync(familyId))!;
        family.Status = OrganizationStatusType.Created;
        family.Enabled = true;
        await organizations.ReplaceAsync(family);
    }

    private async Task<Guid> CreateFamilyAsync(DateTime validUntil)
    {
        await _factory.LoginWithNewAccount(_personalEmail);
        var user = (await _factory.GetService<IUserRepository>().GetByEmailAsync(_personalEmail))!;
        var family = await _factory.GetService<IOrganizationRepository>().CreateAsync(new Organization
        {
            Name = "The Examples",
            BillingEmail = _personalEmail,
            Plan = "Families",
            Enabled = true,
            Seats = 6,
        });
        await _factory.GetService<IOrganizationUserRepository>().CreateAsync(new OrganizationUser
        {
            OrganizationId = family.Id,
            UserId = user.Id,
            Type = OrganizationUserType.Owner,
            Status = OrganizationUserStatusType.Confirmed,
        });
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISaveAccountPlanCommand>().SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Family, family.Id, validUntil, false));
        return family.Id;
    }

    private async Task AssertTermsAsync(Guid familyId, int? days, int percentOff, AccountPlanDiscountSource source)
    {
        var plan = (await _factory.GetService<IAccountPlanRepository>().GetByOrganizationIdAsync(familyId))!;
        Assert.Equal(days.HasValue, plan.ValidUntil.HasValue);
        if (days.HasValue)
        {
            Assert.Equal(days.Value, (plan.ValidUntil!.Value - DateTime.UtcNow).TotalDays, tolerance: 0.1);
        }

        AccountPlanDiscount? discount =
            await _factory.GetService<IAccountPlanDiscountRepository>().GetByAccountPlanIdAsync(plan.Id);
        Assert.Equal(percentOff, discount!.PercentOff);
        Assert.Equal(source, discount.Source);
    }

    private async Task<string?> GetFamilyStateAsync() =>
        (string?)(await GetStaffAsync("stf_2"))["familyVault"]!["state"];

    private async Task<PartnerFamilyClaim?> GetClaimAsync()
    {
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        return (await _factory.GetService<IPartnerFamilyClaimRepository>().GetManyByPartnerBusinessIdAsync(business!.Id))
            .SingleOrDefault();
    }

    private async Task ChangeClaimAsync(Action<PartnerFamilyClaim> change)
    {
        var claim = (await GetClaimAsync())!;
        change(claim);
        await _factory.GetService<IPartnerFamilyClaimRepository>().ReplaceAsync(claim);
    }

    private async Task InviteAsync(HttpStatusCode expected, string? code = null, string staffId = "stf_2")
    {
        var response = await _client.PostAsync($"{BusinessUrl}/staff/{staffId}/family-invitation", null);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {content}");
        Assert.Equal(code, content.Length == 0 ? null : (string?)JsonNode.Parse(content)!["error"]!["code"]);
    }

    private Task<JsonNode> StartAsync(string token, string personalEmail, HttpStatusCode expected) =>
        PostAsync("start", new JsonObject { ["token"] = token, ["personalEmail"] = personalEmail }, expected);

    private Task<JsonNode> PostAsync(string action, string token, HttpStatusCode expected) =>
        PostAsync(action, new JsonObject { ["token"] = token }, expected);

    private async Task<JsonNode> PostAsync(string action, JsonObject body, HttpStatusCode expected)
    {
        var response = await _factory.CreateClient().PostAsJsonAsync($"/family-vault-claim/{action}", body);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {content}");
        return JsonNode.Parse(content)!;
    }

    private IEnumerable<string> PersonalMail() =>
        _factory.Mail.Where(m => m.ToEmails.Contains(_personalEmail)).Select(m => m.TextContent);

    private string LastMail(string email) => _factory.Mail.Last(m => m.ToEmails.Contains(email)).TextContent;

    private string GetToken(string email) =>
        Uri.UnescapeDataString(TokenPattern().Match(LastMail(email)).Groups[1].Value);

    [GeneratedRegex(@"family-vault-(?:claim|offer)\?token=([^\s""]+)")]
    private static partial Regex TokenPattern();
}
