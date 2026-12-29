using System.Net;
using System.Text.Json.Nodes;
using Bit.Api.IntegrationTest.Helpers;
using Bit.Core.AdminConsole.AbilitiesCache;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using NSubstitute;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

/// <summary>Sets up a business through the portal's API, and follows its people.</summary>
public abstract class PartnerTestBase : IClassFixture<PartnerTestFactory>
{
    protected readonly PartnerTestFactory _factory;
    protected readonly HttpClient _client;
    protected readonly string _businessId = $"biz_{Guid.NewGuid():N}";
    protected readonly string _domain = $"{Guid.NewGuid():N}.example.com";
    private long _revision;

    protected PartnerTestBase(PartnerTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreatePartnerClient();
    }

    protected string BusinessUrl => $"/partner/v1/businesses/{_businessId}";

    protected async Task SyncAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISyncPartnerBusinessesCommand>().SyncAllAsync();
    }

    protected async Task ChangeMemberAsync(string staffId, Action<PartnerMember> change)
    {
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        var members = _factory.GetService<IPartnerMemberRepository>();
        var member = (await members.GetByExternalIdAsync(business!.Id, staffId))!;
        change(member);
        await members.ReplaceAsync(member);
    }

    /// <summary>The people that this business's queued events are about, or null for the business itself.</summary>
    protected async Task<IEnumerable<string?>> TakeEventsAsync()
    {
        var repository = _factory.GetService<IPartnerEventRepository>();
        var events = (await repository.GetManyDueAsync(DateTime.UtcNow.AddMinutes(1), 1000))
            .Where(e => e.BusinessExternalId == _businessId).ToList();
        foreach (var partnerEvent in events)
        {
            await repository.DeleteAsync(partnerEvent);
        }

        return events.Select(e => e.MemberExternalId).Order();
    }

    protected string Email(string name) => $"{name}@{_domain}";

    protected JsonObject Staff(string name, string role = "user", IEnumerable<Guid>? sharedVaults = null)
    {
        var body = new JsonObject
        {
            ["revision"] = ++_revision,
            ["name"] = "Alex Example",
            ["workEmail"] = Email(name),
            ["workVault"] = true,
            ["role"] = role,
            ["status"] = "active",
        };
        if (sharedVaults is not null)
        {
            body["sharedVaultIds"] = new JsonArray([.. sharedVaults.Select(id => JsonValue.Create(id))]);
        }

        return body;
    }

    protected JsonObject Leaver(string name, string role = "user", DateTime? leavesAt = null)
    {
        var body = Staff(name, role);
        body["status"] = "left";
        body["leavesAt"] = (leavesAt ?? DateTime.UtcNow.AddMinutes(-1)).ToString("O");
        return body;
    }

    protected static string? State(JsonNode staff) => (string?)staff["workVault"]!["state"];

    protected async Task<JsonNode> PutStaffAsync(string staffId, JsonObject body, HttpStatusCode expected)
    {
        var response = await _client.PutAsJsonAsync($"{BusinessUrl}/staff/{staffId}", body);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {content}");
        var saved = JsonNode.Parse(content)!;
        Assert.Equal(saved.ToJsonString(), (await GetStaffAsync(staffId)).ToJsonString());
        return saved;
    }

    protected async Task<JsonNode> GetStaffAsync(string staffId) =>
        JsonNode.Parse(await _client.GetStringAsync($"{BusinessUrl}/staff/{staffId}"))!;

    protected async Task AssertErrorAsync(string staffId, JsonObject body, HttpStatusCode status, string code)
    {
        var response = await _client.PutAsJsonAsync($"{BusinessUrl}/staff/{staffId}", body);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (string?)JsonNode.Parse(content)!["error"]!["code"]);
        Assert.DoesNotContain(_domain, content);
    }

    protected JsonObject Business(long revision, int seats = 10, int studentSeats = 0, string status = "active") => new()
    {
        ["revision"] = revision,
        ["name"] = "Example Ltd",
        ["status"] = status,
        ["seats"] = seats,
        ["studentSeats"] = studentSeats,
        ["familyOffer"] = "free",
        ["emailDomains"] = new JsonArray(_domain),
        ["firstOwner"] = new JsonObject
        {
            ["staffId"] = "stf_1",
            ["name"] = "Sam Owner",
            ["workEmail"] = Email("owner"),
        },
    };

    protected async Task<JsonNode> PutBusinessAsync(JsonObject body, HttpStatusCode expected)
    {
        var response = await _client.PutAsJsonAsync(BusinessUrl, body);
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {content}");
        return JsonNode.Parse(content)!;
    }

    protected async Task<Guid> CreateBusinessAsync(int seats, int studentSeats)
    {
        await PutBusinessAsync(Business(1, seats, studentSeats), HttpStatusCode.Created);
        return (await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId))!.OrganizationId;
    }

    /// <summary>Creates the business, trusts its domain and finishes the first owner's setup.</summary>
    protected async Task<Guid> SetUpBusinessAsync(int seats = 10, int studentSeats = 0)
    {
        var organizationId = await CreateBusinessAsync(seats, studentSeats);
        await FinishSetupAsync();
        return organizationId;
    }

    protected async Task FinishSetupAsync(string owner = "owner")
    {
        await TrustDomainAsync();
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);

        await JoinAsync(owner);
        var organizationRepository = _factory.GetService<IOrganizationRepository>();
        var organization = (await organizationRepository.GetByIdAsync(business!.OrganizationId))!;
        organization.Status = OrganizationStatusType.Created;
        organization.Enabled = true;
        await organizationRepository.ReplaceAsync(organization);
        await _factory.GetService<IOrganizationAbilityCacheService>().UpsertOrganizationAbilityAsync(organization);
    }

    protected async Task TrustDomainAsync()
    {
        _factory.Dns.ResolveAsync(_domain, Arg.Any<string>()).Returns(true);
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICheckPartnerDomainsCommand>().CheckAllAsync();
    }

    /// <summary>Does what accepting an invitation, and an admin confirming it, would do.</summary>
    protected async Task JoinAsync(
        string name, OrganizationUserStatusType status = OrganizationUserStatusType.Confirmed)
    {
        var organizationUser = (await FindOrganizationUserAsync(name))!;
        await _factory.LoginWithNewAccount(Email(name));
        organizationUser.UserId = (await _factory.GetService<IUserRepository>().GetByEmailAsync(Email(name)))!.Id;
        organizationUser.Email = null;
        organizationUser.Key = "key";
        organizationUser.Status = status;
        await _factory.GetService<IOrganizationUserRepository>().ReplaceAsync(organizationUser);
    }

    protected async Task AddByHandAsync(string name, OrganizationUserType type)
    {
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        await _factory.LoginWithNewAccount(Email(name));
        await OrganizationTestHelpers.CreateUserAsync(_factory, business!.OrganizationId, Email(name), type);
    }

    protected async Task SetStatusAsync(string name, OrganizationUserStatusType status)
    {
        var organizationUser = (await FindOrganizationUserAsync(name))!;
        organizationUser.Status = status;
        await _factory.GetService<IOrganizationUserRepository>().ReplaceAsync(organizationUser);
    }

    protected async Task<OrganizationUser?> FindOrganizationUserAsync(string name)
    {
        var business = await _factory.GetService<IPartnerBusinessRepository>().GetByExternalIdAsync(_businessId);
        var repository = _factory.GetService<IOrganizationUserRepository>();
        var details = (await repository.GetManyDetailsByOrganizationAsync(business!.OrganizationId))
            .FirstOrDefault(u => u.Email == Email(name));
        return details is null ? null : await repository.GetByIdAsync(details.Id);
    }

    protected async Task<Guid> ShowSharedVaultAsync(Guid organizationId, string name)
    {
        var collection = await OrganizationTestHelpers.CreateCollectionAsync(_factory, organizationId, "encrypted");
        await _factory.GetService<IPartnerSharedVaultRepository>()
            .CreateAsync(new PartnerSharedVault { CollectionId = collection.Id, Name = name });
        return collection.Id;
    }

    protected async Task<IEnumerable<Guid>> GetAccessAsync(string name)
    {
        var organizationUser = await FindOrganizationUserAsync(name);
        var (_, access) = await _factory.GetService<IOrganizationUserRepository>()
            .GetByIdWithCollectionsAsync(organizationUser!.Id);
        return access.Select(a => a.Id);
    }

    protected async Task GiveByHandAsync(string name, Guid collectionId)
    {
        var repository = _factory.GetService<IOrganizationUserRepository>();
        var organizationUser = await FindOrganizationUserAsync(name);
        var (user, access) = await repository.GetByIdWithCollectionsAsync(organizationUser!.Id);
        await repository.ReplaceAsync(user!, [.. access, new() { Id = collectionId }]);
    }

    protected IEnumerable<object> MailTo(string name) => _factory.Mail
        .Where(m => m.ToEmails.Contains(Email(name)) || m.BccEmails?.Contains(Email(name)) == true);
}
