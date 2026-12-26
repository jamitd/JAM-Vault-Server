using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Core.AdminConsole.Enums;
using Bit.Core.AdminConsole.Repositories;
using Bit.Core.Auth.IdentityServer;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using NSubstitute;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

public class PartnerBusinessesControllerTests : IClassFixture<PartnerTestFactory>
{
    private readonly PartnerTestFactory _factory;
    private readonly HttpClient _client;
    private readonly string _businessId = $"biz_{Guid.NewGuid():N}";
    private readonly string _domain = $"{Guid.NewGuid():N}.example.com";

    public PartnerBusinessesControllerTests(PartnerTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreatePartnerClient();
    }

    private string Url => $"/partner/v1/businesses/{_businessId}";

    [Fact]
    public async Task Create_InvitesTheOwnerOnlyAfterTheDomainIsVerified()
    {
        var created = await PutAsync(Body(1), HttpStatusCode.Created);

        Assert.Equal("waiting_for_domain", (string?)created["vaultState"]);
        Assert.Equal(0, (int?)created["seatsUsed"]);
        Assert.Null(created["links"]?["members"]);
        Assert.EndsWith($"/portal-domains/{_businessId}", (string?)created["links"]?["confirmDomains"]);
        var domain = Assert.Single(created["domains"]!.AsArray())!;
        Assert.Equal(_domain, (string?)domain["name"]);
        Assert.False((bool?)domain["verified"]);
        var txt = (string?)domain["dnsTxtValue"];
        Assert.NotNull(txt);

        await CheckDomainsAsync();
        Assert.Empty(MailTo($"owner@{_domain}"));
        Assert.Equal("waiting_for_domain", (string?)(await GetAsync())["vaultState"]);

        _factory.Dns.ResolveAsync(_domain, txt).Returns(true);
        await CheckDomainsAsync();
        await CheckDomainsAsync();

        Assert.Single(MailTo($"owner@{_domain}"));
        var ready = await GetAsync();
        Assert.Equal("waiting_for_owner", (string?)ready["vaultState"]);
        Assert.True((bool?)ready["domains"]![0]!["verified"]);
        Assert.Null(ready["links"]?["confirmDomains"]);
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        var policy = await _factory.GetService<IPolicyRepository>()
            .GetByOrganizationIdTypeAsync(business!.OrganizationId, PolicyType.SingleOrg);
        Assert.True(policy?.Enabled);
        Assert.Equal(1, (int?)ready["seatsUsed"]);
    }

    [Fact]
    public async Task Create_GivesTheOrganizationStaffAndStudentSeats()
    {
        await PutAsync(Body(1, seats: 80, studentSeats: 400), HttpStatusCode.Created);

        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        var organization = await _factory.GetService<IOrganizationRepository>().GetByIdAsync(business!.OrganizationId);
        Assert.Equal(480, organization!.Seats);
        Assert.False(organization.Enabled);
        Assert.Equal(OrganizationStatusType.Pending, organization.Status);
        Assert.True(organization.UseOrganizationDomains);
    }

    [Fact]
    public async Task Update_BeforeTheInvitation_CanCorrectTheOwner()
    {
        await PutAsync(Body(1), HttpStatusCode.Created);
        var corrected = Body(2);
        corrected["firstOwner"]!["workEmail"] = $"Right@{_domain}";
        var saved = await PutAsync(corrected, HttpStatusCode.OK);

        _factory.Dns.ResolveAsync(_domain, (string)saved["domains"]![0]!["dnsTxtValue"]!).Returns(true);
        await CheckDomainsAsync();

        Assert.Empty(MailTo($"owner@{_domain}"));
        Assert.Single(MailTo($"right@{_domain}"));
    }

    [Fact]
    public async Task Put_SameRevision_IsAcceptedOnlyWithTheSameDetails()
    {
        await PutAsync(Body(5), HttpStatusCode.Created);

        await PutAsync(Body(5), HttpStatusCode.OK);
        await AssertErrorAsync(Body(5, seats: 11), HttpStatusCode.Conflict, "stale_revision");
        await AssertErrorAsync(Body(4), HttpStatusCode.Conflict, "stale_revision");
        Assert.Equal(5, (long?)(await GetAsync())["revision"]);
    }

    [Fact]
    public async Task Put_RefusesWhatTheContractRulesOut()
    {
        await AssertErrorAsync(Body(1, seats: 10, studentSeats: 51), HttpStatusCode.BadRequest, "invalid_request");

        var unknownField = Body(1);
        unknownField["secret-field"] = "x";
        await AssertErrorAsync(unknownField, HttpStatusCode.BadRequest, "invalid_request");

        var numericStatus = Body(1);
        numericStatus["status"] = 0;
        await AssertErrorAsync(numericStatus, HttpStatusCode.BadRequest, "invalid_request");

        var publicDomain = Body(1);
        publicDomain["emailDomains"] = new JsonArray("gmail.com");
        await AssertErrorAsync(publicDomain, HttpStatusCode.BadRequest, "invalid_request");

        var noDomain = Body(1);
        noDomain["emailDomains"] = new JsonArray();
        await AssertErrorAsync(noDomain, HttpStatusCode.BadRequest, "invalid_request");

        var ownerElsewhere = Body(1);
        ownerElsewhere["firstOwner"]!["workEmail"] = "owner@elsewhere.example";
        await AssertErrorAsync(ownerElsewhere, HttpStatusCode.BadRequest, "invalid_request");

        var noOwner = Body(1);
        noOwner.Remove("firstOwner");
        await AssertErrorAsync(noOwner, HttpStatusCode.BadRequest, "invalid_request");

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Put_DomainStillUsedByAMember_IsRefused()
    {
        await PutAsync(Body(1), HttpStatusCode.Created);
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        await _factory.GetService<IOrganizationUserRepository>().CreateAsync(new OrganizationUser
        {
            OrganizationId = business!.OrganizationId,
            Email = $"someone@{_domain}",
            Status = OrganizationUserStatusType.Revoked,
        });

        var body = Body(2);
        body["emailDomains"] = new JsonArray("other.example");
        body["firstOwner"]!["workEmail"] = "owner@other.example";

        await AssertErrorAsync(body, HttpStatusCode.Conflict, "domain_has_accounts");
    }

    [Fact]
    public async Task Put_DomainVerifiedByAnotherBusiness_IsRefused()
    {
        var saved = await PutAsync(Body(1), HttpStatusCode.Created);
        _factory.Dns.ResolveAsync(_domain, (string)saved["domains"]![0]!["dnsTxtValue"]!).Returns(true);
        await CheckDomainsAsync();

        var response = await _client.PutAsJsonAsync($"{Url}_2", Body(1));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("domain_in_use", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Put_Suspended_ThenActive()
    {
        await PutAsync(Body(1), HttpStatusCode.Created);

        Assert.Equal("suspended", (string?)(await PutAsync(Body(2, status: "suspended"), HttpStatusCode.OK))["status"]);
        Assert.Equal("active", (string?)(await PutAsync(Body(3), HttpStatusCode.OK))["status"]);
    }

    [Fact]
    public async Task WithoutThePartnerScope_IsRefused()
    {
        var withoutToken = await _factory.CreatePartnerClient(null).GetAsync(Url);
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);
        Assert.Equal("unauthorised", await ReadErrorCodeAsync(withoutToken));

        var withAUsersToken = await _factory.CreatePartnerClient(ApiScopes.Api).GetAsync(Url);
        Assert.Equal(HttpStatusCode.Forbidden, withAUsersToken.StatusCode);
        Assert.Equal("forbidden", await ReadErrorCodeAsync(withAUsersToken));
    }

    [Fact]
    public async Task FromAnotherAddress_IsRefused()
    {
        using var factory = new PartnerTestFactory();
        factory.UpdateConfiguration("globalSettings:partner:allowedIpAddresses", "9.9.9.9");

        var response = await factory.CreatePartnerClient().PutAsJsonAsync(Url, Body(1));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("forbidden", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task SwitchedOff_LooksLikeItDoesNotExist()
    {
        using var factory = new PartnerTestFactory();
        factory.UpdateConfiguration("globalSettings:partner:enabled", "false");

        var response = await factory.CreatePartnerClient().PutAsJsonAsync(Url, Body(1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private JsonObject Body(long revision, int seats = 10, int studentSeats = 0, string status = "active") => new()
    {
        ["revision"] = revision,
        ["name"] = "Example Ltd",
        ["status"] = status,
        ["seats"] = seats,
        ["studentSeats"] = studentSeats,
        ["familyOffer"] = "half_price",
        ["emailDomains"] = new JsonArray(_domain),
        ["firstOwner"] = new JsonObject
        {
            ["staffId"] = "staff_1",
            ["name"] = "Sam Owner",
            ["workEmail"] = $"owner@{_domain}",
        },
    };

    private async Task<JsonNode> PutAsync(JsonObject body, HttpStatusCode expected)
    {
        var response = await _client.PutAsJsonAsync(Url, body);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {content}");
        return JsonNode.Parse(content)!;
    }

    private async Task<JsonNode> GetAsync() => JsonNode.Parse(await _client.GetStringAsync(Url))!;

    private async Task AssertErrorAsync(JsonObject body, HttpStatusCode status, string code)
    {
        var response = await _client.PutAsJsonAsync(Url, body);
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await ReadErrorCodeAsync(response));
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = document.RootElement.GetProperty("error");
        Assert.StartsWith("req_", error.GetProperty("requestId").GetString());
        return error.GetProperty("code").GetString();
    }

    private async Task CheckDomainsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICheckPartnerDomainsCommand>().CheckAllAsync();
    }

    private IEnumerable<object> MailTo(string email) =>
        _factory.Mail.Where(m => m.ToEmails.Contains(email) || m.BccEmails?.Contains(email) == true);
}
