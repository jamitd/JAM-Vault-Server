using System.Security.Cryptography;
using System.Text.Json;
using Bit.Core.Settings;
using Bit.Identity.IdentityServer.SignIn;
using Bit.Identity.IntegrationTest.Helpers;
using Bit.IntegrationTestCommon.Factories;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Bit.Identity.IntegrationTest;

/// <summary>
/// How the customer portal gets an access token with its own private key.
/// </summary>
public class PartnerSignInTests : IDisposable
{
    private const string _clientId = "jam-customer-portal";

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly ECDsa _nextKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly RecordingLoggerProvider _logs = new();
    private readonly IdentityApplicationFactory _factory = new();

    public PartnerSignInTests()
    {
        _factory.UpdateConfiguration("globalSettings:partner:enabled", "true");
        _factory.UpdateConfiguration("globalSettings:partner:publicKeys", $"{Export(_key)}, {Export(_nextKey)}");
        _logs.Record(_factory);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _key.Dispose();
        _nextKey.Dispose();
    }

    [Fact]
    public async Task EitherKey_GetsAShortTokenForThePartnerApiOnly()
    {
        foreach (var key in new[] { _key, _nextKey, _key })
        {
            var (status, body) = await PostAsync(Form(Sign(key)));

            Assert.True(status == StatusCodes.Status200OK, body.ToString());
            Assert.Equal(900, body.GetProperty("expires_in").GetInt32());
            Assert.False(body.TryGetProperty("refresh_token", out _));
            var token = new JsonWebToken(body.GetProperty("access_token").GetString());
            Assert.Equal("api.partner", Assert.Single(token.Claims, c => c.Type == "scope").Value);
            Assert.Equal(_clientId, token.GetClaim("client_id").Value);
            Assert.Equal(TimeSpan.FromMinutes(15), token.ValidTo - token.ValidFrom);
            Assert.DoesNotContain(token.Claims, c => c.Type == "sub");
        }
    }

    [Fact]
    public async Task AnAssertion_WorksOnce_EvenWhenSentTwiceAtTheSameTime()
    {
        var form = Form(Sign(_key));

        var answers = await Task.WhenAll(PostAsync(form), PostAsync(form), PostAsync(form));

        Assert.Single(answers, answer => answer.Status == StatusCodes.Status200OK);
        await AssertRefusedAsync(form);
    }

    [Fact]
    public async Task AWrongAssertion_IsRefused()
    {
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var now = DateTime.UtcNow;
        string[] wrong =
        [
            Sign(otherKey),
            Sign(_key, d => d.Issuer = "web"),
            Sign(_key, d => d.Audience = "https://elsewhere.example/connect/token"),
            Sign(_key, d => d.Claims["sub"] = "web"),
            Sign(_key, d => d.Claims.Remove("sub")),
            Sign(_key, d => d.Claims["jti"] = "short"),
            Sign(_key, d => d.Claims.Remove("jti")),
            Sign(_key, d => (d.IssuedAt, d.NotBefore, d.Expires) = (now.AddMinutes(-9), now.AddMinutes(-9), now.AddMinutes(-4))),
            Sign(_key, d => d.Expires = now.AddMinutes(10)),
            Sign(_key, d => (d.NotBefore, d.Expires) = (now.AddMinutes(3), now.AddMinutes(5))),
            Sign(_key, d => d.Expires = null, setTimes: false),
            Unsigned(),
            SignedWithThePublicKeyAsASecret(),
            "nonsense",
            new string('a', 5_000),
        ];

        foreach (var assertion in wrong)
        {
            await AssertRefusedAsync(Form(assertion));
        }
    }

    [Fact]
    public async Task NoAssertion_OrAnotherScope_IsRefused()
    {
        var none = Form(Sign(_key));
        none.Remove("client_assertion");
        await AssertRefusedAsync(none);

        none["client_secret"] = Export(_key)[..100];
        await AssertRefusedAsync(none);

        var otherType = Form(Sign(_key));
        otherType["client_assertion_type"] = "urn:ietf:params:oauth:client-assertion-type:saml2-bearer";
        await AssertRefusedAsync(otherType);

        var otherScope = Form(Sign(_key));
        otherScope["scope"] = "api";
        await AssertRefusedAsync(otherScope, "invalid_scope");

        var otherGrant = Form(Sign(_key));
        otherGrant["grant_type"] = "password";
        await AssertRefusedAsync(otherGrant, "unauthorized_client");
    }

    [Fact]
    public async Task WhileTheConnectionIsOff_NobodySignsIn()
    {
        _factory.UpdateConfiguration("globalSettings:partner:enabled", "false");

        await AssertRefusedAsync(Form(Sign(_key)));
    }

    [Fact]
    public async Task TheAssertionAndToken_AreNotLogged()
    {
        var form = Form(Sign(_key));

        var (_, body) = await PostAsync(form);
        await AssertRefusedAsync(form);

        Assert.NotEmpty(_logs.Messages);
        foreach (var secret in new[] { form["client_assertion"], body.GetProperty("access_token").GetString()! })
        {
            Assert.DoesNotContain(_logs.Messages, message => message.Contains(secret, StringComparison.Ordinal));
        }
    }

    private static string Export(ECDsa key) => Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());

    private string Sign(ECDsa key, Action<SecurityTokenDescriptor>? change = null, bool setTimes = true) =>
        Create(new SigningCredentials(new ECDsaSecurityKey(key), SecurityAlgorithms.EcdsaSha256), change, setTimes);

    private string Unsigned() => Create(null);

    private string SignedWithThePublicKeyAsASecret() => Create(new SigningCredentials(
        new SymmetricSecurityKey(_key.ExportSubjectPublicKeyInfo()), SecurityAlgorithms.HmacSha256));

    private string Create(SigningCredentials? credentials, Action<SecurityTokenDescriptor>? change = null,
        bool setTimes = true)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _clientId,
            Audience = _factory.GetService<GlobalSettings>().BaseServiceUri.Identity + SignInEndpoints.Token,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["sub"] = _clientId, ["jti"] = Guid.NewGuid().ToString() },
            SigningCredentials = credentials,
        };
        change?.Invoke(descriptor);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = setTimes }.CreateToken(descriptor);
    }

    private static Dictionary<string, string> Form(string assertion) => new()
    {
        ["grant_type"] = "client_credentials",
        ["client_id"] = _clientId,
        ["scope"] = "api.partner",
        ["client_assertion_type"] = "urn:ietf:params:oauth:client-assertion-type:jwt-bearer",
        ["client_assertion"] = assertion,
    };

    private async Task AssertRefusedAsync(Dictionary<string, string> form, string error = "invalid_client")
    {
        var (status, body) = await PostAsync(form);
        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal(error, body.GetProperty("error").GetString());
    }

    private async Task<(int Status, JsonElement Body)> PostAsync(Dictionary<string, string> form)
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsync(SignInEndpoints.Token, new FormUrlEncodedContent(form));
        return ((int)response.StatusCode,
            JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync()));
    }
}
