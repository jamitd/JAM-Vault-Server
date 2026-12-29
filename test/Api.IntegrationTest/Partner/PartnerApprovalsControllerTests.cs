using System.Net;
using System.Text.Json.Nodes;
using Bit.Core.Auth.Enums;
using Bit.Core.Auth.Models;
using Bit.Core.Auth.Repositories;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using OtpNet;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

public class PartnerApprovalsControllerTests(PartnerTestFactory factory) : PartnerTestBase(factory)
{
    private const string _authenticatorKey = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP";
    private Guid _organizationId;

    private string Url => $"/organizations/{_organizationId}/portal-approvals";

    [Fact]
    public async Task Approve_NewAdmin_SendsTheInvitation_AndTellsTheOwners()
    {
        var owner = await SetUpAsync();
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
        var request = await GetOnlyRequestAsync(owner);
        Assert.Equal("join", (string?)request["change"]);
        Assert.Equal(Email("boss"), (string?)request["email"]);
        Assert.Equal((int)OrganizationUserType.Admin, (int?)request["newRole"]);

        Assert.True(await ApproveAsync(owner, request));

        Assert.Equal("invited", State(await GetStaffAsync("stf_2")));
        Assert.Equal("admin", (string?)(await GetStaffAsync("stf_2"))["role"]);
        Assert.Equal(OrganizationUserType.Admin, (await FindOrganizationUserAsync("boss"))!.Type);
        Assert.Single(MailTo("boss"));
        Assert.Contains("approved these changes", _factory.Mail.Last(m => m.ToEmails.Contains(Email("owner"))).TextContent);
    }

    [Fact]
    public async Task Approve_Promotion_ThenDemotionOfAnOwner()
    {
        var owner = await SetUpAsync();
        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.OK);
        await JoinAsync("alex");
        await PutStaffAsync("stf_2", Staff("alex", role: "owner"), HttpStatusCode.Accepted);

        Assert.True(await ApproveAsync(owner, await GetOnlyRequestAsync(owner)));
        Assert.Equal(OrganizationUserType.Owner, (await FindOrganizationUserAsync("alex"))!.Type);
        Assert.Equal("owner", (string?)(await GetStaffAsync("stf_2"))["role"]);

        await PutStaffAsync("stf_2", Staff("alex"), HttpStatusCode.Accepted);
        Assert.True(await ApproveAsync(owner, await GetOnlyRequestAsync(owner), codeOffset: 1));
        Assert.Equal(OrganizationUserType.User, (await FindOrganizationUserAsync("alex"))!.Type);
    }

    [Fact]
    public async Task Approve_OwnerLeaving_LocksTheAccount()
    {
        var owner = await SetUpAsync();
        await AddByHandAsync("second", OrganizationUserType.Owner);
        await PutStaffAsync("stf_2", Staff("second", role: "owner"), HttpStatusCode.OK);
        await PutStaffAsync("stf_2", Leaver("second", role: "owner"), HttpStatusCode.Accepted);

        Assert.True(await ApproveAsync(owner, await GetOnlyRequestAsync(owner)));

        Assert.Equal("locked", State(await GetStaffAsync("stf_2")));
        var user = await _factory.GetService<IUserRepository>().GetByEmailAsync(Email("second"));
        Assert.NotNull(await _factory.GetService<IAccountLockRepository>().GetByUserIdAsync(user!.Id));
    }

    [Fact]
    public async Task EarlierLeavingDate_KeepsTheOldDateWhenRefused_AndLocksTheAccountWhenApproved()
    {
        var owner = await SetUpAsync();
        await AddByHandAsync("second", OrganizationUserType.Owner);
        await PutStaffAsync("stf_2", Staff("second", role: "owner"), HttpStatusCode.OK);
        var planned = Leaver("second", role: "owner", leavesAt: DateTime.UtcNow.AddDays(30));
        await PutStaffAsync("stf_2", planned, HttpStatusCode.Accepted);
        Assert.True(await ApproveAsync(owner, await GetOnlyRequestAsync(owner)));

        await PutStaffAsync("stf_2", Leaver("second", role: "owner"), HttpStatusCode.Accepted);
        await SendAnswerAsync(owner, "refuse", await GetOnlyRequestAsync(owner));
        await SyncAsync();
        var refused = await GetStaffAsync("stf_2");
        Assert.Null(refused["pending"]);
        Assert.Equal("ready", State(refused));

        await PutStaffAsync("stf_2", Leaver("second", role: "owner"), HttpStatusCode.Accepted);
        Assert.True(await ApproveAsync(owner, await GetOnlyRequestAsync(owner), codeOffset: 1));
        Assert.Equal("locked", State(await GetStaffAsync("stf_2")));
    }

    [Fact]
    public async Task Approve_ClosingAndNewDomain()
    {
        var owner = await SetUpAsync();
        var body = Business(2, status: "closed");
        body["emailDomains"] = new JsonArray(_domain, $"new.{_domain}");
        await PutBusinessAsync(body, HttpStatusCode.Accepted);
        var request = await GetOnlyRequestAsync(owner);
        Assert.Equal("closed", (string?)request["change"]);
        Assert.Equal($"new.{_domain}", (string?)Assert.Single(request["newDomains"]!.AsArray()));

        Assert.True(await ApproveAsync(owner, request));

        var saved = JsonNode.Parse(await _client.GetStringAsync(BusinessUrl))!;
        Assert.Equal("closed", (string?)saved["status"]);
        Assert.Equal("view_only", (string?)saved["vaultState"]);
        Assert.Null(saved["pending"]);
        var added = saved["domains"]!.AsArray().Single(d => (string?)d!["name"] == $"new.{_domain}")!;
        Assert.False((bool)added["verified"]!);
    }

    [Fact]
    public async Task Approve_AfterThePortalChangedTheRequest_DoesNothing()
    {
        var owner = await SetUpAsync();
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
        var seen = await GetOnlyRequestAsync(owner);
        await PutStaffAsync("stf_2", Staff("boss", role: "owner"), HttpStatusCode.Accepted);

        var result = await SendAnswerAsync(owner, "approve", seen, Code());

        Assert.False((bool)result["done"]!);
        Assert.Equal("request_changed", (string?)result["code"]);
        Assert.Null(await FindOrganizationUserAsync("boss"));
    }

    [Fact]
    public async Task Approve_AboutYourself_NeedsAnotherOwner()
    {
        var owner = await SetUpAsync();
        await PutStaffAsync("stf_1", Staff("owner", role: "owner"), HttpStatusCode.OK);
        await AddByHandAsync("second", OrganizationUserType.Owner);
        await PutStaffAsync("stf_1", Staff("owner"), HttpStatusCode.Accepted);
        var request = await GetOnlyRequestAsync(owner);
        Assert.True((bool)request["isAboutYou"]!);

        foreach (var answer in new[] { "approve", "refuse" })
        {
            var result = await SendAnswerAsync(owner, answer, request, Code());
            Assert.Equal("request_about_you", (string?)result["code"]);
        }

        Assert.Equal(OrganizationUserType.Owner, (await FindOrganizationUserAsync("owner"))!.Type);
    }

    [Fact]
    public async Task Approve_WrongCodes_AreLimited()
    {
        var owner = await SetUpAsync();
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
        var request = await GetOnlyRequestAsync(owner);

        for (var i = 0; i < 5; i++)
        {
            Assert.Contains("not right", await SendRefusedApprovalAsync(owner, request, "abcdef"));
        }

        Assert.Contains("too many wrong codes", await SendRefusedApprovalAsync(owner, request, Code()));
        Assert.Null(await FindOrganizationUserAsync("boss"));
    }

    [Fact]
    public async Task Approve_WithoutStrongTwoStep_IsRefused()
    {
        var owner = await SetUpAsync(twoStep: TwoFactorProviderType.Email);
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
        var request = await GetOnlyRequestAsync(owner);

        Assert.Contains("Turn on two-step login", await SendRefusedApprovalAsync(owner, request, "123456"));
    }

    [Fact]
    public async Task Refuse_DropsTheRequest_AndDoesNotAskAgain()
    {
        var owner = await SetUpAsync();
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);

        var result = await SendAnswerAsync(owner, "refuse", await GetOnlyRequestAsync(owner));
        await SyncAsync();

        Assert.True((bool)result["done"]!);
        var staff = await GetStaffAsync("stf_2");
        Assert.Null(staff["pending"]);
        Assert.Equal("none", State(staff));
    }

    [Fact]
    public async Task OnlyOwnersCanSeeOrAnswer()
    {
        var owner = await SetUpAsync();
        await AddByHandAsync("admin", OrganizationUserType.Admin);
        await PutStaffAsync("stf_2", Staff("boss", role: "admin"), HttpStatusCode.Accepted);
        var request = await GetOnlyRequestAsync(owner);
        var admin = await CreateUserClientAsync("admin", TwoFactorProviderType.Authenticator);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(admin, "approve", request, Code())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(admin, "refuse", request)).StatusCode);

        // The portal's own key is not a way in either.
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(_client, "approve", request, Code())).StatusCode);
    }

    private async Task<HttpClient> SetUpAsync(TwoFactorProviderType twoStep = TwoFactorProviderType.Authenticator)
    {
        _organizationId = await SetUpBusinessAsync();
        return await CreateUserClientAsync("owner", twoStep);
    }

    private async Task<HttpClient> CreateUserClientAsync(string name, TwoFactorProviderType twoStep)
    {
        var users = _factory.GetService<IUserRepository>();
        var user = (await users.GetByEmailAsync(Email(name)))!;
        user.SetTwoFactorProviders(new Dictionary<TwoFactorProviderType, TwoFactorProvider>
        {
            [twoStep] = new()
            {
                Enabled = true,
                MetaData = new() { ["Key"] = _authenticatorKey, ["Email"] = Email(name) },
            },
        });
        await users.ReplaceAsync(user);
        return _factory.CreateUserClient(user.Id);
    }

    private static string Code(int offset = 0) => new Totp(Base32Encoding.ToBytes(_authenticatorKey))
        .ComputeTotp(DateTime.UtcNow.AddSeconds(30 * offset));

    private async Task<JsonNode> GetOnlyRequestAsync(HttpClient client) =>
        Assert.Single(JsonNode.Parse(await client.GetStringAsync(Url))!["requests"]!.AsArray())!;

    private async Task<bool> ApproveAsync(HttpClient client, JsonNode request, int codeOffset = 0) =>
        (bool)(await SendAnswerAsync(client, "approve", request, Code(codeOffset)))["done"]!;

    private async Task<JsonNode> SendAnswerAsync(HttpClient client, string answer, JsonNode request, string? code = null)
    {
        var response = await PostAsync(client, answer, request, code);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {content}");
        return Assert.Single(JsonNode.Parse(content)!["results"]!.AsArray())!;
    }

    private async Task<string> SendRefusedApprovalAsync(HttpClient client, JsonNode request, string code)
    {
        var response = await PostAsync(client, "approve", request, code);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private Task<HttpResponseMessage> PostAsync(HttpClient client, string answer, JsonNode request, string? code = null)
    {
        var body = new JsonObject
        {
            ["requests"] = new JsonArray(new JsonObject
            {
                ["id"] = (string?)request["id"],
                ["version"] = (string?)request["version"],
            }),
        };
        if (code is not null)
        {
            body["twoFactorProvider"] = (int)TwoFactorProviderType.Authenticator;
            body["twoFactorToken"] = code;
        }

        return client.PostAsJsonAsync($"{Url}/{answer}", body);
    }
}
