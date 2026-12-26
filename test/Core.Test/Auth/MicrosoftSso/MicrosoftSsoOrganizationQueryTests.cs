using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.MicrosoftSso;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Auth.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Settings;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Auth.MicrosoftSso;

public class MicrosoftSsoOrganizationQueryTests
{
    [Theory]
    [InlineData(true, true, true, true, true, true)]
    [InlineData(false, true, true, true, true, false)]
    [InlineData(true, false, true, true, true, false)]
    [InlineData(true, true, false, true, true, false)]
    [InlineData(true, true, true, false, true, false)]
    [InlineData(true, true, true, true, false, false)]
    public async Task Get_OnlyReturnsOrganizationThatCanUseIt(bool serverConfigured, bool organizationEnabled, bool useSso,
        bool ssoEnabled, bool hasTenant, bool expected)
    {
        var organization = new Organization { Id = Guid.NewGuid(), Enabled = organizationEnabled, UseSso = useSso };
        var tenantId = Guid.NewGuid();
        var config = new SsoConfig { Enabled = ssoEnabled };
        config.SetData(new SsoConfigurationData { MicrosoftTenantId = hasTenant ? tenantId : null });

        var organizationRepository = Substitute.For<IOrganizationRepository>();
        organizationRepository.GetByIdAsync(organization.Id).Returns(organization);
        organizationRepository.GetByIdentifierAsync("acme.example").Returns(organization);
        var ssoConfigRepository = Substitute.For<ISsoConfigRepository>();
        ssoConfigRepository.GetByOrganizationIdAsync(organization.Id).Returns(config);
        var settings = new GlobalSettings
        {
            MicrosoftSso = { ClientId = "client", ClientSecret = serverConfigured ? "secret" : "" },
        };
        var sut = new MicrosoftSsoOrganizationQuery(organizationRepository, ssoConfigRepository, settings);

        var results = new[]
        {
            await sut.GetByIdAsync(organization.Id),
            await sut.GetByIdentifierAsync("acme.example"),
        };

        Assert.All(results, result => Assert.Equal(expected ? tenantId : null, result?.TenantId));
        Assert.Null(await sut.GetByIdentifierAsync("unknown.example"));
    }
}
