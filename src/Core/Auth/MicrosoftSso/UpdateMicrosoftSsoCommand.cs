using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Enums;
using Bit.Core.AdminConsole.OrganizationFeatures.Policies;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Enums;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Auth.Repositories;
using Bit.Core.Auth.Services;
using Bit.Core.Exceptions;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Settings;

namespace Bit.Core.Auth.MicrosoftSso;

public class UpdateMicrosoftSsoCommand(
    ISsoConfigRepository ssoConfigRepository,
    ISsoConfigService ssoConfigService,
    IOrganizationDomainRepository organizationDomainRepository,
    IOrganizationService organizationService,
    IPolicyQuery policyQuery,
    GlobalSettings globalSettings) : IUpdateMicrosoftSsoCommand
{
    /// <summary>
    /// The tenant that Microsoft uses for all personal accounts, such as Outlook.com.
    /// </summary>
    private static readonly Guid _personalAccountsTenantId = new("9188040d-6c67-4c5b-b112-36a304b66dad");

    private const int IdentifierMaxLength = 50;

    public async Task UpdateAsync(Organization organization, bool enabled, Guid? tenantId)
    {
        if (tenantId == Guid.Empty || tenantId == _personalAccountsTenantId)
        {
            throw new BadRequestException("This is not the tenant ID of a business.");
        }

        if (enabled)
        {
            await PrepareToEnableAsync(organization, tenantId);
        }
        else if ((await policyQuery.RunAsync(organization.Id, PolicyType.RequireSso)).Enabled)
        {
            throw new BadRequestException(
                "Turn off the policy that requires single sign-on first. Otherwise members could not log in.");
        }

        var config = await ssoConfigRepository.GetByOrganizationIdAsync(organization.Id)
            ?? new SsoConfig { OrganizationId = organization.Id };
        config.Enabled = enabled;
        config.SetData(new SsoConfigurationData
        {
            ConfigType = SsoType.OpenIdConnect,
            MemberDecryptionType = MemberDecryptionType.MasterPassword,
            MicrosoftTenantId = tenantId,
        });
        await ssoConfigService.SaveAsync(config, organization);
    }

    private async Task PrepareToEnableAsync(Organization organization, Guid? tenantId)
    {
        if (!globalSettings.MicrosoftSso.IsConfigured)
        {
            throw new BadRequestException("Sign in with Microsoft is not set up on this server.");
        }

        if (!organization.UseSso)
        {
            throw new BadRequestException("Your plan does not include single sign-on.");
        }

        if (tenantId is null)
        {
            throw new BadRequestException("Enter your Microsoft tenant ID.");
        }

        var domains = await organizationDomainRepository.GetVerifiedDomainsByOrganizationIdsAsync([organization.Id]);
        var domain = domains.Select(d => d.DomainName).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault()
            ?? throw new BadRequestException("Verify a domain that your business owns first.");

        // The apps start a sign-in with this. A verified domain belongs to one organization and is easy to type.
        if (string.IsNullOrWhiteSpace(organization.Identifier))
        {
            organization.Identifier = domain.Length <= IdentifierMaxLength ? domain : organization.Id.ToString();
            await organizationService.UpdateAsync(organization);
        }
    }
}
