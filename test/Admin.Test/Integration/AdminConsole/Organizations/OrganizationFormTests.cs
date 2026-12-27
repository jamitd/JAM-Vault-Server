using Admin.Test.Integration.Factories;
using Bit.Core.AdminConsole.Enums.Provider;
using Bit.Test.Common.Helpers;

namespace Admin.Test.Integration.AdminConsole.Organizations;

public class OrganizationFormTests(AdminApplicationFactory factory) : IClassFixture<AdminApplicationFactory>
{
    private const string PrivilegedControlsCheckbox = "name=\"UsePam\"";

    [Theory]
    [InlineData(ProviderType.Msp)]
    [InlineData(ProviderType.Reseller)]
    [InlineData(ProviderType.BusinessUnit)]
    public async Task Edit_ProviderManagedOrganization_ShowsPrivilegedControls(ProviderType providerType)
    {
        var (_, organizationId) = await factory.CreateProviderOrganizationAsync(providerType);
        var client = await factory.SignInAdminAsync();

        var response = await client.GetAsync($"/organizations/edit/{organizationId}");

        await Assert.SuccessResponseAsync(response);
        Assert.Contains(PrivilegedControlsCheckbox, await response.Content.ReadAsStringAsync());
    }
}
