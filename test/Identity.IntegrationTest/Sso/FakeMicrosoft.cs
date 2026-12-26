using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Bit.Identity.IntegrationTest.Sso;

/// <summary>
/// Answers in place of login.microsoftonline.com, so that everything on our side runs as it does for a real sign-in.
/// </summary>
public sealed class FakeMicrosoft : HttpMessageHandler
{
    public const string ClientId = "11111111-2222-3333-4444-555555555555";
    public const string ClientSecret = "secret-from-microsoft";
    public const string Code = "code-from-microsoft";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RsaSecurityKey _key;

    public FakeMicrosoft() => _key = new RsaSecurityKey(_rsa) { KeyId = "key-1" };

    /// <summary>The claims of the next ID token. A test changes them to see what is accepted.</summary>
    public Dictionary<string, object> Claims { get; } = [];
    public string? Issuer { get; set; }
    public string Audience { get; set; } = ClientId;
    public DateTime Expires { get; set; } = DateTime.UtcNow.AddMinutes(10);

    /// <summary>The tenants that Microsoft says the signing key is for.</summary>
    public string KeyIssuer { get; set; } = "https://login.microsoftonline.com/{tenantid}/v2.0";

    /// <summary>When set, signs with this key instead of the one that Microsoft publishes.</summary>
    public SecurityKey? OtherKey { get; set; }

    /// <summary>What our server sent to get the ID token.</summary>
    public Dictionary<string, string> TokenRequest { get; private set; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Assert.Equal("login.microsoftonline.com", request.RequestUri!.Host);
        const string prefix = "https://login.microsoftonline.com/organizations";
        switch (request.RequestUri.AbsolutePath)
        {
            case "/organizations/v2.0/.well-known/openid-configuration":
                return Json(new Dictionary<string, object>
                {
                    ["issuer"] = "https://login.microsoftonline.com/{tenantid}/v2.0",
                    ["authorization_endpoint"] = $"{prefix}/oauth2/v2.0/authorize",
                    ["token_endpoint"] = $"{prefix}/oauth2/v2.0/token",
                    ["jwks_uri"] = $"{prefix}/discovery/v2.0/keys",
                });
            case "/organizations/discovery/v2.0/keys":
                var parameters = _rsa.ExportParameters(false);
                return Json(new
                {
                    keys = new[]
                    {
                        new
                        {
                            kty = "RSA",
                            use = "sig",
                            kid = _key.KeyId,
                            n = Base64UrlEncoder.Encode(parameters.Modulus),
                            e = Base64UrlEncoder.Encode(parameters.Exponent),
                            issuer = KeyIssuer,
                        },
                    },
                });
            case "/organizations/oauth2/v2.0/token":
                TokenRequest = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct))
                    .ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
                return Json(new Dictionary<string, object>
                {
                    ["token_type"] = "Bearer",
                    ["access_token"] = "not-used",
                    ["expires_in"] = 3600,
                    ["id_token"] = CreateIdToken(),
                });
            default:
                return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    protected override void Dispose(bool disposing)
    {
        _rsa.Dispose();
        base.Dispose(disposing);
    }

    private string CreateIdToken() => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = Issuer ?? $"https://login.microsoftonline.com/{Claims["tid"]}/v2.0",
        Audience = Audience,
        IssuedAt = Expires.AddHours(-1),
        NotBefore = Expires.AddHours(-1),
        Expires = Expires,
        Claims = Claims,
        SigningCredentials = new SigningCredentials(OtherKey ?? _key, SecurityAlgorithms.RsaSha256),
    });

    private static HttpResponseMessage Json(object body) => new() { Content = JsonContent.Create(body) };
}
