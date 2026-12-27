using System.Net;
using System.Text.Json;
using Bit.Api.IntegrationTest.Factories;
using Bit.Api.IntegrationTest.Helpers;
using Bit.Api.Vault.Models.Request;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Enums;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.Enums;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Models.Data;
using Bit.Core.Repositories;
using Bit.Core.Vault.Entities;
using Bit.Core.Vault.Enums;
using Bit.Core.Vault.Repositories;
using Xunit;

namespace Bit.Api.IntegrationTest.Billing;

public class AccountPlanTests : IClassFixture<ApiApplicationFactory>, IAsyncLifetime
{
    private const string _encryptedName =
        "2.3Uk+WNBIoU5xzmVFNcoWzz==|1MsPIYuRfdOHfu/0uY6H2Q==|/98sp4wb6pHP1VTZ9JcNCYgQjEUMFPlqJgCwRk1YXKg=";

    private readonly ApiApplicationFactory _factory;
    private readonly HttpClient _client;
    private readonly string _email = $"plan-{Guid.NewGuid()}@example.com";

    private Guid _userId;

    public AccountPlanTests(ApiApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        await _factory.LoginWithNewAccount(_email);
        await new LoginHelper(_factory, _client).LoginAsync(_email);
        _userId = (await _factory.GetService<IUserRepository>().GetByEmailAsync(_email))!.Id;
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task IndividualPlan_CanWriteWhileActive_AndOnlyReadWhenSuspended()
    {
        await SavePlanAsync(suspended: false);
        Assert.Equal(HttpStatusCode.OK, (await CreateFolderAsync()).StatusCode);

        await SavePlanAsync(suspended: true);
        var refused = await CreateFolderAsync();
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("view and export", await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/folders")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/sync")).StatusCode);

        await SavePlanAsync(suspended: false);
        Assert.Equal(HttpStatusCode.OK, (await CreateFolderAsync()).StatusCode);
    }

    [Fact]
    public async Task MemberOfViewOnlyAndActiveOrganizations_CanOnlyChangeItemsInTheActiveOne()
    {
        var viewOnlyItem = await CreateOrganizationItemAsync(suspended: true);
        var activeItem = await CreateOrganizationItemAsync(suspended: false);

        var refused = await _client.PutAsync($"/ciphers/{viewOnlyItem}/delete", null);
        var allowed = await _client.PutAsync($"/ciphers/{activeItem}/delete", null);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("view and export", await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/ciphers/{viewOnlyItem}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CreateFolderAsync()).StatusCode);
    }

    [Fact]
    public async Task LockedAccount_ExistingAccessTokenIsRefused()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/sync")).StatusCode);

        await _factory.GetService<IAccountLockRepository>().CreateAsync(new AccountLock { UserId = _userId });

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/sync")).StatusCode);
    }

    [Fact]
    public async Task GetPlans_ReturnsTheUsersOwnPlanAndTheirOrganizations()
    {
        var validUntil = new DateTime(2099, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        await CreateOrganizationItemAsync(suspended: false);
        await SavePlanAsync(suspended: false, validUntil);

        var response = await _client.GetFromJsonAsync<JsonElement>("/account/plans");

        var plans = response.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(2, plans.Count);
        var own = Assert.Single(plans, p => p.GetProperty("organizationId").ValueKind == JsonValueKind.Null);
        Assert.Equal((int)AccountPlanType.Individual, own.GetProperty("type").GetInt32());
        Assert.Equal((int)AccountPlanState.Active, own.GetProperty("state").GetInt32());
        Assert.Equal(validUntil, own.GetProperty("validUntil").GetDateTime());
    }

    [Fact]
    public async Task GetPlans_SignedOut_IsRefused()
    {
        using var signedOut = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await signedOut.GetAsync("/account/plans")).StatusCode);
    }

    private async Task<Guid> CreateOrganizationItemAsync(bool suspended)
    {
        var organization = await _factory.GetService<IOrganizationRepository>().CreateAsync(new Organization
        {
            Name = "Test",
            BillingEmail = _email,
            Plan = "Enterprise",
            PlanType = PlanType.EnterpriseAnnually,
            Status = OrganizationStatusType.Created,
            Enabled = true,
            AllowAdminAccessToAllCollectionItems = true,
        });
        var member = await _factory.GetService<IOrganizationUserRepository>().CreateAsync(new OrganizationUser
        {
            OrganizationId = organization.Id,
            UserId = _userId,
            Key = "key",
            Type = OrganizationUserType.Owner,
            Status = OrganizationUserStatusType.Confirmed,
        });
        var collection = new Collection { OrganizationId = organization.Id, Name = _encryptedName };
        await _factory.GetService<ICollectionRepository>().CreateAsync(collection, [],
            [new CollectionAccessSelection { Id = member.Id, Manage = true }]);
        var cipher = new Cipher { OrganizationId = organization.Id, Type = CipherType.Login, Data = "{}" };
        await _factory.GetService<ICipherRepository>().CreateAsync(cipher, [collection.Id]);

        var result = await _factory.GetService<ISaveAccountPlanCommand>().SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Business, organization.Id, null, suspended));
        Assert.True(result.IsSuccess);
        return cipher.Id;
    }

    private async Task SavePlanAsync(bool suspended, DateTime? validUntil = null)
    {
        var result = await _factory.GetService<ISaveAccountPlanCommand>().SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Individual, _userId, validUntil, suspended));
        Assert.True(result.IsSuccess);
    }

    private Task<HttpResponseMessage> CreateFolderAsync() =>
        _client.PostAsJsonAsync("/folders", new FolderRequestModel { Name = _encryptedName });
}
