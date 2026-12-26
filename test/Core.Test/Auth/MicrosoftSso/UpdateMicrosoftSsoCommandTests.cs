using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Enums;
using Bit.Core.AdminConsole.Models.Data.Organizations.Policies;
using Bit.Core.AdminConsole.OrganizationFeatures.Policies;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Enums;
using Bit.Core.Auth.MicrosoftSso;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Auth.Repositories;
using Bit.Core.Auth.Services;
using Bit.Core.Entities;
using Bit.Core.Exceptions;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Settings;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Auth.MicrosoftSso;

public class UpdateMicrosoftSsoCommandTests
{
    private readonly ISsoConfigRepository _ssoConfigRepository = Substitute.For<ISsoConfigRepository>();
    private readonly ISsoConfigService _ssoConfigService = Substitute.For<ISsoConfigService>();
    private readonly IOrganizationDomainRepository _organizationDomainRepository =
        Substitute.For<IOrganizationDomainRepository>();
    private readonly IOrganizationService _organizationService = Substitute.For<IOrganizationService>();
    private readonly IPolicyQuery _policyQuery = Substitute.For<IPolicyQuery>();
    private readonly GlobalSettings _globalSettings = new()
    {
        MicrosoftSso = { ClientId = "client", ClientSecret = "secret" },
    };
    private readonly Organization _organization = new() { Id = Guid.NewGuid(), UseSso = true };
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly UpdateMicrosoftSsoCommand _sut;

    public UpdateMicrosoftSsoCommandTests()
    {
        _sut = new UpdateMicrosoftSsoCommand(_ssoConfigRepository, _ssoConfigService, _organizationDomainRepository,
            _organizationService, _policyQuery, _globalSettings);
        SetVerifiedDomains("beta.example", "acme.example");
        SetRequireSsoPolicy(false);
    }

    [Fact]
    public async Task UpdateAsync_Enable_SavesTenantAndSetsIdentifier()
    {
        await _sut.UpdateAsync(_organization, true, _tenantId);

        Assert.Equal("acme.example", _organization.Identifier);
        await _organizationService.Received(1).UpdateAsync(_organization);
        await _ssoConfigService.Received(1).SaveAsync(Arg.Is<SsoConfig>(c => c.Enabled &&
            c.OrganizationId == _organization.Id && c.GetData().MicrosoftTenantId == _tenantId), _organization);
    }

    [Fact]
    public async Task UpdateAsync_Enable_KeepsIdentifier()
    {
        _organization.Identifier = "chosen";

        await _sut.UpdateAsync(_organization, true, _tenantId);

        Assert.Equal("chosen", _organization.Identifier);
        await _organizationService.DidNotReceiveWithAnyArgs().UpdateAsync(default!);
    }

    [Fact]
    public async Task UpdateAsync_Enable_LongDomain_UsesOrganizationId()
    {
        SetVerifiedDomains($"{new string('a', 50)}.example");

        await _sut.UpdateAsync(_organization, true, _tenantId);

        Assert.Equal(_organization.Id.ToString(), _organization.Identifier);
    }

    [Fact]
    public async Task UpdateAsync_ReplacesOtherKindOfSso()
    {
        var existing = new SsoConfig { Id = 7, OrganizationId = _organization.Id };
        existing.SetData(new SsoConfigurationData
        {
            ConfigType = SsoType.Saml2,
            MemberDecryptionType = MemberDecryptionType.TrustedDeviceEncryption,
        });
        _ssoConfigRepository.GetByOrganizationIdAsync(_organization.Id).Returns(existing);

        await _sut.UpdateAsync(_organization, true, _tenantId);

        await _ssoConfigService.Received(1).SaveAsync(Arg.Is<SsoConfig>(c => c.Id == 7 &&
            c.GetData().MemberDecryptionType == MemberDecryptionType.MasterPassword), _organization);
    }

    [Fact]
    public async Task UpdateAsync_Enable_ServerNotConfigured_Throws()
    {
        _globalSettings.MicrosoftSso.ClientSecret = null;

        await AssertRefusedAsync(true, _tenantId);
    }

    [Fact]
    public async Task UpdateAsync_Enable_PlanWithoutSso_Throws()
    {
        _organization.UseSso = false;

        await AssertRefusedAsync(true, _tenantId);
    }

    [Fact]
    public async Task UpdateAsync_Enable_NoVerifiedDomain_Throws()
    {
        SetVerifiedDomains();

        await AssertRefusedAsync(true, _tenantId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("9188040d-6c67-4c5b-b112-36a304b66dad")]
    public async Task UpdateAsync_Enable_NotABusinessTenant_Throws(string? tenantId) =>
        await AssertRefusedAsync(true, tenantId is null ? null : Guid.Parse(tenantId));

    [Fact]
    public async Task UpdateAsync_Disable_WhileRequired_Throws()
    {
        SetRequireSsoPolicy(true);

        await AssertRefusedAsync(false, _tenantId);
    }

    [Fact]
    public async Task UpdateAsync_Disable_NeedsNothingElse()
    {
        SetVerifiedDomains();
        _organization.UseSso = false;
        _globalSettings.MicrosoftSso.ClientId = null;

        await _sut.UpdateAsync(_organization, false, null);

        await _ssoConfigService.Received(1).SaveAsync(Arg.Is<SsoConfig>(c => !c.Enabled), _organization);
    }

    private async Task AssertRefusedAsync(bool enabled, Guid? tenantId)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => _sut.UpdateAsync(_organization, enabled, tenantId));
        await _ssoConfigService.DidNotReceiveWithAnyArgs().SaveAsync(default!, default!);
    }

    private void SetRequireSsoPolicy(bool enabled) =>
        _policyQuery.RunAsync(_organization.Id, PolicyType.RequireSso)
            .Returns(new PolicyStatus(_organization.Id, PolicyType.RequireSso) { Enabled = enabled });

    private void SetVerifiedDomains(params string[] domains) =>
        _organizationDomainRepository.GetVerifiedDomainsByOrganizationIdsAsync(Arg.Any<IEnumerable<Guid>>())
            .Returns(domains.Select(domain => new OrganizationDomain { DomainName = domain }));
}
