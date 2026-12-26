using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Settings;

namespace Bit.Core.Auth.MicrosoftSso;

public class MicrosoftSsoOrganizationQuery(
    IOrganizationRepository organizationRepository,
    ISsoConfigRepository ssoConfigRepository,
    GlobalSettings globalSettings) : IMicrosoftSsoOrganizationQuery
{
    public async Task<MicrosoftSsoOrganization?> GetByIdentifierAsync(string identifier) =>
        await GetAsync(await organizationRepository.GetByIdentifierAsync(identifier));

    public async Task<MicrosoftSsoOrganization?> GetByIdAsync(Guid organizationId) =>
        await GetAsync(await organizationRepository.GetByIdAsync(organizationId));

    private async Task<MicrosoftSsoOrganization?> GetAsync(Organization? organization)
    {
        if (!globalSettings.MicrosoftSso.IsConfigured || organization is not { Enabled: true, UseSso: true })
        {
            return null;
        }

        var config = await ssoConfigRepository.GetByOrganizationIdAsync(organization.Id);
        return config is { Enabled: true } && config.GetData().MicrosoftTenantId is { } tenantId
            ? new MicrosoftSsoOrganization(organization, tenantId)
            : null;
    }
}
