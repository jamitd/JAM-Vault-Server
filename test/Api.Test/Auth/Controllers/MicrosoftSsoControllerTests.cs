using Bit.Api.Auth.Controllers;
using Bit.Api.Auth.Models.Request;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.MicrosoftSso;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Auth.Repositories;
using Bit.Core.Context;
using Bit.Core.Exceptions;
using Bit.Core.Repositories;
using Bit.Core.Settings;
using NSubstitute;
using Xunit;

namespace Bit.Api.Test.Auth.Controllers;

public class MicrosoftSsoControllerTests
{
    private readonly ICurrentContext _currentContext = Substitute.For<ICurrentContext>();
    private readonly IOrganizationRepository _organizationRepository = Substitute.For<IOrganizationRepository>();
    private readonly ISsoConfigRepository _ssoConfigRepository = Substitute.For<ISsoConfigRepository>();
    private readonly IUpdateMicrosoftSsoCommand _updateCommand = Substitute.For<IUpdateMicrosoftSsoCommand>();
    private readonly GlobalSettings _globalSettings = new()
    {
        MicrosoftSso = { ClientId = "client", ClientSecret = "the-secret" },
    };
    private readonly Organization _organization = new() { Id = Guid.NewGuid(), Identifier = "acme.example" };
    private readonly MicrosoftSsoController _sut;

    public MicrosoftSsoControllerTests()
    {
        _organizationRepository.GetByIdAsync(_organization.Id).Returns(_organization);
        _sut = new MicrosoftSsoController(_currentContext, _organizationRepository, _ssoConfigRepository, _updateCommand,
            _globalSettings);
    }

    [Fact]
    public async Task Get_ReturnsSettings()
    {
        _currentContext.ManageSso(_organization.Id).Returns(true);
        var tenantId = Guid.NewGuid();
        var config = new SsoConfig { Enabled = true };
        config.SetData(new SsoConfigurationData { MicrosoftTenantId = tenantId });
        _ssoConfigRepository.GetByOrganizationIdAsync(_organization.Id).Returns(config);

        var response = await _sut.Get(_organization.Id);

        Assert.True(response.Available);
        Assert.True(response.Enabled);
        Assert.Equal(tenantId, response.TenantId);
        Assert.Equal("acme.example", response.Identifier);
        Assert.Equal("client", response.ClientId);
        Assert.DoesNotContain("the-secret", System.Text.Json.JsonSerializer.Serialize(response));
    }

    [Fact]
    public async Task Get_OtherKindOfSso_IsNotShownAsEnabled()
    {
        _currentContext.ManageSso(_organization.Id).Returns(true);
        _ssoConfigRepository.GetByOrganizationIdAsync(_organization.Id)
            .Returns(new SsoConfig { Enabled = true, Data = "{}" });

        Assert.False((await _sut.Get(_organization.Id)).Enabled);
    }

    [Fact]
    public async Task Get_WithoutPermission_NotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.Get(_organization.Id));

    [Fact]
    public async Task Put_Owner_Saves()
    {
        _currentContext.OrganizationOwner(_organization.Id).Returns(true);
        var model = new MicrosoftSsoRequestModel { Enabled = true, TenantId = Guid.NewGuid() };

        await _sut.Put(_organization.Id, model);

        await _updateCommand.Received(1).UpdateAsync(_organization, true, model.TenantId);
    }

    [Fact]
    public async Task Put_AdministratorWhoIsNotOwner_NotFound()
    {
        _currentContext.ManageSso(_organization.Id).Returns(true);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.Put(_organization.Id, new MicrosoftSsoRequestModel { Enabled = true, TenantId = Guid.NewGuid() }));

        await _updateCommand.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default, default);
    }
}
