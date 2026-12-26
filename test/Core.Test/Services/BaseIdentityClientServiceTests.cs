using Bit.Core.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Services;

public class BaseIdentityClientServiceTests
{
    [Theory]
    [InlineData("https://vault.example.com/api", "https://vault.example.com/api/")]
    [InlineData("https://vault.example.com/api/", "https://vault.example.com/api/")]
    [InlineData("https://api.example.com", "https://api.example.com/")]
    [InlineData("http://notifications:5000", "http://notifications:5000/")]
    public void Constructor_BaseAddress_AlwaysEndsWithSlash(string configuredUri, string expectedBaseAddress)
    {
        var sut = new TestIdentityClientService(CreateHttpClientFactory(), configuredUri);

        Assert.Equal(expectedBaseAddress, sut.ClientBaseAddress);
        Assert.Equal(expectedBaseAddress, sut.IdentityBaseAddress);
    }

    private static IHttpClientFactory CreateHttpClientFactory()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient());
        return factory;
    }

    private class TestIdentityClientService(IHttpClientFactory httpFactory, string uri)
        : BaseIdentityClientService(httpFactory, uri, uri, "scope", "id", "secret",
            Substitute.For<ILogger<BaseIdentityClientService>>())
    {
        public string? ClientBaseAddress => Client.BaseAddress?.ToString();
        public string? IdentityBaseAddress => IdentityClient.BaseAddress?.ToString();
    }
}
