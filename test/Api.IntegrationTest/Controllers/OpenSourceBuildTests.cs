using System.Net;
using Bit.Api.Dirt.Controllers;
using Bit.Api.IntegrationTest.Factories;
using Bit.IntegrationTestCommon;
using Xunit;

namespace Bit.Api.IntegrationTest.Controllers;

/// <summary>
/// Guards the open source build: every service a controller needs must be registered without the commercial modules.
/// </summary>
public class OpenSourceBuildTests : IClassFixture<ApiApplicationFactory>
{
    private readonly ApiApplicationFactory _factory;

    public OpenSourceBuildTests(ApiApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void AllControllers_CanBeConstructed()
    {
        // The Teams bot is only registered when Teams credentials are configured.
        ControllerActivation.AssertAllControllersCanBeConstructed(
            _factory.Services, except: typeof(TeamsIntegrationController));
    }

    [Fact]
    public async Task SecretsManagerRoute_IsNotMapped()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync($"/organizations/{Guid.NewGuid()}/secrets");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
