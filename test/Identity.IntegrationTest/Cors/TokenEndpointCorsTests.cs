using Bit.Core.Settings;
using Bit.IntegrationTestCommon.Factories;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Bit.Identity.IntegrationTest.Cors;

/// <summary>
/// Browser clients (web vault, Safari extension, desktop) call the token endpoint cross-origin. The application policy
/// from <c>Startup</c> answers for it. These tests pin the origins that it allows.
/// </summary>
public class TokenEndpointCorsTests : IClassFixture<IdentityApplicationFactory>
{
    private const string TokenEndpointPath = "/connect/token";
    private const string UnknownOrigin = "https://attacker.example";

    private readonly IdentityApplicationFactory _factory;

    public TokenEndpointCorsTests(IdentityApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("file://")]
    [InlineData("bw-desktop-file://bundle")]
    public async Task TokenEndpointPreflight_FromClientOrigin_AllowsOrigin(string origin)
    {
        var context = await SendTokenEndpointPreflightAsync(origin);

        Assert.Equal(StatusCodes.Status204NoContent, context.Response.StatusCode);
        Assert.Equal(origin, context.Response.Headers[HeaderNames.AccessControlAllowOrigin].ToString());
    }

    [Fact]
    public async Task TokenEndpointPreflight_FromWebVaultOrigin_AllowsOrigin()
    {
        var vaultOrigin = GetWebVaultOrigin();

        var context = await SendTokenEndpointPreflightAsync(vaultOrigin);

        Assert.Equal(StatusCodes.Status204NoContent, context.Response.StatusCode);
        Assert.Equal(vaultOrigin, context.Response.Headers[HeaderNames.AccessControlAllowOrigin].ToString());
    }

    [Fact]
    public async Task TokenEndpointPreflight_FromUnknownOrigin_DoesNotAllowOrigin()
    {
        var context = await SendTokenEndpointPreflightAsync(UnknownOrigin);

        Assert.False(context.Response.Headers.ContainsKey(HeaderNames.AccessControlAllowOrigin));
    }

    private string GetWebVaultOrigin()
    {
        var vaultOrigin = _factory.Services.GetRequiredService<GlobalSettings>().BaseServiceUri.Vault;
        Assert.False(string.IsNullOrWhiteSpace(vaultOrigin), "The test host must configure a web vault origin.");
        return vaultOrigin;
    }

    private Task<HttpContext> SendTokenEndpointPreflightAsync(string origin)
    {
        return _factory.Server.SendAsync(httpContext =>
        {
            httpContext.Request.Method = HttpMethods.Options;
            httpContext.Request.Path = TokenEndpointPath;
            httpContext.Request.Headers.Origin = origin;
            httpContext.Request.Headers.AccessControlRequestMethod = HttpMethods.Post;
        });
    }
}
