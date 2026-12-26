using System.Collections.Specialized;
using Bit.Identity.IdentityServer.Protocol;
using Bit.Identity.IdentityServer.SignIn;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using NSubstitute;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.SignIn;

public class AuthorizationRequestValidatorTests
{
    private const string RedirectUri = "https://vault.example.com/sso-connector.html";

    private readonly Client _client = new()
    {
        ClientId = "web",
        AllowedGrantTypes = [GrantType.AuthorizationCode],
        AllowedScopes = ["api"],
        AllowOfflineAccess = true,
        RedirectUris = [RedirectUri],
    };
    private readonly AuthorizationRequestValidator _sut;

    public AuthorizationRequestValidatorTests()
    {
        var clientStore = Substitute.For<IClientStore>();
        clientStore.FindClientByIdAsync("web", Arg.Any<CancellationToken>()).Returns(_client);
        _sut = new AuthorizationRequestValidator(clientStore);
    }

    [Fact]
    public async Task ValidateAsync_ValidRequest_ReturnsIt()
    {
        var parameters = CreateParameters(("domain_hint", "example"));

        var result = await _sut.ValidateAsync(parameters, CancellationToken.None);

        Assert.Null(result.Error);
        Assert.NotNull(result.Request);
        Assert.Same(_client, result.Request.Client);
        Assert.Equal(RedirectUri, result.Request.RedirectUri);
        Assert.Equal(["api", "offline_access"], result.Request.Scopes);
        Assert.Equal("example", result.Request.Parameters["domain_hint"]);
    }

    [Theory]
    [InlineData("client_id", null, "invalid_request")]
    [InlineData("client_id", "unknown", "unauthorized_client")]
    [InlineData("redirect_uri", null, "invalid_request")]
    [InlineData("redirect_uri", "https://evil.example.com/", "invalid_request")]
    [InlineData("redirect_uri", RedirectUri + "/", "invalid_request")]
    [InlineData("redirect_uri", RedirectUri + "?next=evil", "invalid_request")]
    [InlineData("redirect_uri", RedirectUri + "@evil.example.com", "invalid_request")]
    [InlineData("redirect_uri", "https://VAULT.example.com/sso-connector.html", "invalid_request")]
    [InlineData("response_type", null, "unsupported_response_type")]
    [InlineData("response_type", "token", "unsupported_response_type")]
    [InlineData("response_type", "code token", "unsupported_response_type")]
    [InlineData("scope", null, "invalid_scope")]
    [InlineData("scope", "internal", "invalid_scope")]
    [InlineData("code_challenge_method", null, "invalid_request")]
    [InlineData("code_challenge_method", "plain", "invalid_request")]
    [InlineData("code_challenge", null, "invalid_request")]
    [InlineData("code_challenge", "short", "invalid_request")]
    public async Task ValidateAsync_InvalidParameter_IsRefused(string name, string? value, string expectedError)
    {
        var result = await _sut.ValidateAsync(CreateParameters((name, value)), CancellationToken.None);

        Assert.Null(result.Request);
        Assert.Equal(expectedError, result.Error);
    }

    [Fact]
    public async Task ValidateAsync_DisabledClient_IsRefused()
    {
        _client.Enabled = false;

        Assert.Null((await _sut.ValidateAsync(CreateParameters(), CancellationToken.None)).Request);
    }

    [Fact]
    public async Task ValidateAsync_ClientWithoutTheCodeGrant_IsRefused()
    {
        _client.AllowedGrantTypes = [GrantType.ClientCredentials];

        Assert.Null((await _sut.ValidateAsync(CreateParameters(), CancellationToken.None)).Request);
    }

    [Theory]
    [InlineData("client_id", "web")]
    [InlineData("redirect_uri", RedirectUri)]
    [InlineData("redirect_uri", "https://evil.example.com/")]
    public async Task ValidateAsync_RepeatedParameter_IsRefused(string name, string value)
    {
        var parameters = CreateParameters();
        parameters.Add(name, value);

        Assert.Null((await _sut.ValidateAsync(parameters, CancellationToken.None)).Request);
    }

    [Theory]
    [InlineData("", "/connect/authorize")]
    [InlineData("", "/connect/authorize/callback")]
    [InlineData("/identity", "/identity/connect/authorize/callback")]
    public async Task ReadReturnUrlAsync_OwnAuthorizeEndpoint_ReturnsTheRequest(string pathBase, string path)
    {
        var request = await _sut.ReadReturnUrlAsync(path + CreateQuery(), new PathString(pathBase),
            CancellationToken.None);

        Assert.Equal(RedirectUri, request?.RedirectUri);
    }

    [Theory]
    [InlineData("https://evil.example.com/connect/authorize")]
    [InlineData("//evil.example.com/connect/authorize")]
    [InlineData(@"\\evil.example.com/connect/authorize")]
    [InlineData(@"/\evil.example.com/connect/authorize")]
    [InlineData("/connect/authorize/../../evil")]
    [InlineData("/connect/authorize/callback/more")]
    [InlineData("connect/authorize")]
    [InlineData(" /connect/authorize")]
    [InlineData("/identity/connect/authorize")]
    [InlineData("/account/login")]
    [InlineData("")]
    [InlineData("~/")]
    public async Task ReadReturnUrlAsync_AnyOtherAddress_ReturnsNull(string address)
    {
        Assert.Null(await _sut.ReadReturnUrlAsync(address + CreateQuery(), PathString.Empty, CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/connect/authorize")]
    [InlineData("/connect/authorize?")]
    public async Task ReadReturnUrlAsync_NoRequest_ReturnsNull(string? returnUrl)
    {
        Assert.Null(await _sut.ReadReturnUrlAsync(returnUrl, PathString.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task ReadReturnUrlAsync_InvalidRequest_ReturnsNull()
    {
        var returnUrl = "/connect/authorize" + CreateQuery(("redirect_uri", "https://evil.example.com/"));

        Assert.Null(await _sut.ReadReturnUrlAsync(returnUrl, PathString.Empty, CancellationToken.None));
    }

    private static NameValueCollection CreateParameters(params (string Name, string? Value)[] changes)
    {
        var parameters = new NameValueCollection
        {
            ["client_id"] = "web",
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "api offline_access",
            ["state"] = "state",
            ["code_challenge"] = new string('a', 43),
            ["code_challenge_method"] = "S256",
        };
        foreach (var (name, value) in changes)
        {
            if (value is null)
            {
                parameters.Remove(name);
            }
            else
            {
                parameters[name] = value;
            }
        }
        return parameters;
    }

    private static string CreateQuery(params (string Name, string? Value)[] changes)
    {
        var parameters = CreateParameters(changes);
        return QueryHelpers.AddQueryString("",
            parameters.AllKeys.ToDictionary(name => name!, name => parameters[name]));
    }
}
