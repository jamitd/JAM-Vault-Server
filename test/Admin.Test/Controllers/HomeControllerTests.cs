using System.Net;
using Bit.Admin;
using Bit.Admin.Controllers;
using Bit.Admin.Customers;
using Bit.Admin.Services;
using Bit.Admin.Updates;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Partner.Queries;
using Bit.Core.Settings;
using Bit.Test.Common.MockedHttpClient;
using Bitwarden.Server.Sdk.Environment;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Admin.Test.Controllers;

public class HomeControllerTests
{
    private readonly IHttpClientFactory _httpClientFactory = Substitute.For<IHttpClientFactory>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task GetLatestVersion_NoAddressConfigured_MakesNoRequest(string? address)
    {
        var result = await CreateController(address).GetLatestVersion(ProjectType.Core, CancellationToken.None);

        Assert.Equal("-", Assert.IsType<JsonResult>(result).Value);
        _httpClientFactory.DidNotReceiveWithAnyArgs().CreateClient(default!);
    }

    [Fact]
    public async Task GetLatestVersion_AddressConfigured_ReadsVersionFromIt()
    {
        const string Address = "https://example.com/version.json";
        var handler = new MockedHttpMessageHandler();
        handler.When(Address)
            .RespondWith(HttpStatusCode.OK)
            .WithContent("application/json", """{"versions":{"coreVersion":"1.2.3","webVersion":"4.5.6"}}""");
        _httpClientFactory.CreateClient(HomeController.ExternalHttpClientName).Returns(new HttpClient(handler));

        var result = await CreateController(Address).GetLatestVersion(ProjectType.Web, CancellationToken.None);

        Assert.Equal("4.5.6", Assert.IsType<JsonResult>(result).Value);
        Assert.Equal(Address, Assert.Single(handler.CapturedRequests).RequestUri?.ToString());
    }

    private HomeController CreateController(string? latestVersionUri) => new(
        new GlobalSettings(),
        Options.Create(new AdminSettings { LatestVersionUri = latestVersionUri }),
        _httpClientFactory,
        Substitute.For<ILogger<HomeController>>(),
        Substitute.For<IBitwardenEnvironment>(),
        Substitute.For<ICustomerRepository>(),
        Substitute.For<IActivityReader>(),
        Substitute.For<IPartnerWaitingDomainsQuery>(),
        Substitute.For<IAccessControlService>(),
        Substitute.For<IServerUpdates>(),
        TimeProvider.System);
}
