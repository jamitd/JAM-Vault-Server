using System.Net;
using System.Text.Json.Nodes;
using Bit.Api.IntegrationTest.Helpers;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Xunit;

namespace Bit.Api.IntegrationTest.Partner;

public class PartnerSharedVaultsControllerTests(PartnerTestFactory factory) : PartnerTestBase(factory)
{
    [Fact]
    public async Task AnAdmin_CanShowChangeAndHideASharedVault()
    {
        var organizationId = await SetUpBusinessAsync();
        var collection = await OrganizationTestHelpers.CreateCollectionAsync(_factory, organizationId, "encrypted");
        await AddByHandAsync("admin", OrganizationUserType.Admin);
        var admin = await SignInAsync("admin");
        var url = $"/organizations/{organizationId}/portal-shared-vaults/{collection.Id}";
        Assert.Empty(await GetShownAsync());

        await PutAsync(admin, url, new() { ["name"] = "Marketing" });
        await PutAsync(admin, url, new() { ["name"] = "Library", ["canEdit"] = true, ["studentsAllowed"] = true });

        var shown = Assert.Single(await GetShownAsync())!;
        Assert.Equal("Library", (string?)shown["name"]);
        Assert.True((bool)shown["studentsAllowed"]!);

        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync(url)).StatusCode);
        Assert.Empty(await GetShownAsync());
    }

    [Fact]
    public async Task OthersCannot()
    {
        var organizationId = await SetUpBusinessAsync();
        var collection = await OrganizationTestHelpers.CreateCollectionAsync(_factory, organizationId, "encrypted");
        await AddByHandAsync("alex", OrganizationUserType.User);
        var url = $"/organizations/{organizationId}/portal-shared-vaults/{collection.Id}";
        var body = new JsonObject { ["name"] = "Marketing" };

        Assert.Equal(HttpStatusCode.NotFound, (await (await SignInAsync("alex")).PutAsJsonAsync(url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PutAsJsonAsync(url, body)).StatusCode);

        // A shared vault of another business.
        var elsewhere = $"/organizations/{organizationId}/portal-shared-vaults/{Guid.NewGuid()}";
        Assert.Equal(HttpStatusCode.NotFound,
            (await (await SignInAsync("owner")).PutAsJsonAsync(elsewhere, body)).StatusCode);
        Assert.Empty(await GetShownAsync());
    }

    private async Task<JsonArray> GetShownAsync() =>
        JsonNode.Parse(await _client.GetStringAsync($"{BusinessUrl}/shared-vaults"))!["sharedVaults"]!.AsArray();

    private static async Task PutAsync(HttpClient client, string url, JsonObject body)
    {
        var response = await client.PutAsJsonAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<HttpClient> SignInAsync(string name) =>
        _factory.CreateUserClient((await _factory.GetService<IUserRepository>().GetByEmailAsync(Email(name)))!.Id);
}
