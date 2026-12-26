using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.Enums;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Platform.Installations;
using Bit.Core.Repositories;
using Bit.Core.Settings;
using Bit.Core.Utilities;
using Bit.IntegrationTestCommon;
using Bit.IntegrationTestCommon.Factories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Xunit;
using static Bit.Identity.IntegrationTest.Helpers.PasswordGrantTestHelpers;

#nullable enable

namespace Bit.Identity.IntegrationTest.WireContract;

/// <summary>
/// Pins what the sign-in endpoints put on the wire: status codes, headers, response bodies, and the headers and
/// claims of access tokens. The apps in customers' hands depend on all of it.
/// </summary>
/// <remarks>
/// <c>sign-in-wire-contract.json</c> was recorded from the sign-in service this server used before it moved to
/// OpenIddict, so a passing test shows that the apps cannot tell the two apart. Each deliberate difference is listed
/// in <c>WireContract/README.md</c>. To record a new contract, set <c>RECORD_SIGN_IN_WIRE_CONTRACT</c> to the full
/// path of the file to write, and review the diff.
/// </remarks>
public partial class SignInWireContractTests
{
    private const string RecordVariable = "RECORD_SIGN_IN_WIRE_CONTRACT";
    private const string ContractPath = "WireContract/sign-in-wire-contract.json";
    private const string InstallationKey = "installation-key";

    private static readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly JsonObject _actual = [];

    [Fact]
    public async Task SignInEndpoints_MatchTheRecordedContract()
    {
        using var factory = new IdentityApplicationFactory();
        await RegisterUserAsync(factory);
        var user = (await factory.Services.GetRequiredService<IUserRepository>().GetByEmailAsync(DefaultUsername))!;

        await RecordPasswordAsync(factory);
        await RecordMalformedAsync(factory);
        await RecordRefreshAsync(factory);
        await RecordClientCredentialsAsync(factory, user);
        await RecordOtherGrantsAsync(factory);
        await RecordAuthorizationCodeAsync(factory, user);
        await RecordAuthorizeErrorsAsync(factory);
        await RecordUnusedEndpointsAsync(factory);

        var recordPath = Environment.GetEnvironmentVariable(RecordVariable);
        if (!string.IsNullOrEmpty(recordPath))
        {
            await File.WriteAllTextAsync(recordPath, _actual.ToJsonString(_json) + "\n");
            return;
        }

        var expected = JsonNode.Parse(await File.ReadAllTextAsync(ContractPath))!.AsObject();
        Assert.Equal(expected.Select(p => p.Key), _actual.Select(p => p.Key));
        Assert.All(expected, entry =>
            Assert.Equal(entry.Value!.ToJsonString(_json), _actual[entry.Key]!.ToJsonString(_json)));
    }

    private async Task RecordPasswordAsync(IdentityApplicationFactory factory)
    {
        foreach (var clientId in new[]
        {
            BitwardenClient.Web, BitwardenClient.Browser, BitwardenClient.Desktop, BitwardenClient.Mobile,
            BitwardenClient.Cli, BitwardenClient.DirectoryConnector,
        })
        {
            await PostAsync(factory, $"password: {clientId}", Password(("client_id", clientId)));
        }

        await PostAsync(factory, "password: scope api only", Password(("scope", "api")));
        await PostAsync(factory, "password: scopes in reverse order", Password(("scope", "offline_access api")));
        await PostAsync(factory, "password: scope repeated", Password(("scope", "api api offline_access")));
        await PostAsync(factory, "password: no scope", Password(("scope", null)));
        await PostAsync(factory, "password: scope offline_access only", Password(("scope", "offline_access")));
        await PostAsync(factory, "password: scope of another client", Password(("scope", "api.push")));
        await PostAsync(factory, "password: unknown scope", Password(("scope", "api nonsense")));
        await PostAsync(factory, "password: scope openid", Password(("scope", "api openid")));
        await PostAsync(factory, "password: email in capitals", Password(("username", DefaultUsername.ToUpperInvariant())));
        await PostAsync(factory, "password: unneeded client secret", Password(("client_secret", "unneeded")));
        await PostAsync(factory, "password: wrong password", Password(("password", "wrong")));
        await PostAsync(factory, "password: unknown user", Password(("username", "nobody@email.qa")));
        await PostAsync(factory, "password: no username", Password(("username", null)));
        await PostAsync(factory, "password: no password", Password(("password", null)));
        await PostAsync(factory, "password: empty password", Password(("password", "")));
        await PostAsync(factory, "password: username too long", Password(("username", new string('a', 300))));
        await PostAsync(factory, "password: password too long", Password(("password", new string('a', 300))));
        await PostAsync(factory, "password: no device", Password(("deviceIdentifier", null)));
    }

    private async Task RecordMalformedAsync(IdentityApplicationFactory factory)
    {
        await PostAsync(factory, "malformed: empty form", []);
        await PostAsync(factory, "malformed: no grant type", Password(("grant_type", null)));
        await PostAsync(factory, "malformed: unknown grant type", Password(("grant_type", "nonsense")));
        await PostAsync(factory, "malformed: grant type too long", Password(("grant_type", new string('a', 300))));
        await PostAsync(factory, "malformed: no client", Password(("client_id", null)));
        await PostAsync(factory, "malformed: unknown client", Password(("client_id", "nonsense")));
        await PostAsync(factory, "malformed: unknown client prefix", Password(("client_id", "nonsense.nonsense")));
        await PostAsync(factory, "malformed: client too long", Password(("client_id", new string('a', 300))));
        await PostAsync(factory, "malformed: send client asks for the password grant",
            Password(("client_id", BitwardenClient.Send), ("scope", "api.send.access")));
        await PostAsync(factory, "malformed: web client asks for the client credentials grant",
            Password(("grant_type", "client_credentials")));
        await PostAsync(factory, "malformed: web client asks for the device code grant",
            Password(("grant_type", "urn:ietf:params:oauth:grant-type:device_code"), ("device_code", "nonsense")));
        await PostAsync(factory, "malformed: web client asks for the token exchange grant",
            Password(("grant_type", "urn:ietf:params:oauth:grant-type:token-exchange"), ("subject_token", "a"),
                ("subject_token_type", "urn:ietf:params:oauth:token-type:access_token")));

        await RecordAsync("malformed: GET", await factory.Server.GetAsync("/connect/token"));
        await RecordAsync("malformed: JSON body", await factory.Server.PostAsync("/connect/token",
            new StringContent("{}", Encoding.UTF8, "application/json")));
    }

    private async Task RecordRefreshAsync(IdentityApplicationFactory factory)
    {
        var (_, refreshToken) = await factory.TokenFromPasswordAsync(DefaultUsername, DefaultPassword);

        await PostAsync(factory, "refresh: first use", Refresh(refreshToken));
        var again = await PostAsync(factory, "refresh: second use", Refresh(refreshToken));
        Assert.Equal(refreshToken, again.GetProperty("refresh_token").GetString());
        await PostAsync(factory, "refresh: fewer scopes", Refresh(refreshToken, ("scope", "api")));
        await PostAsync(factory, "refresh: more scopes", Refresh(refreshToken, ("scope", "api offline_access api.push")));
        await PostAsync(factory, "refresh: another client", Refresh(refreshToken, ("client_id", BitwardenClient.Desktop)));
        await PostAsync(factory, "refresh: unknown token", Refresh("nonsense"));
        await PostAsync(factory, "refresh: token too long", Refresh(new string('a', 5000)));
        await PostAsync(factory, "refresh: no token", Refresh(null));
        await PostAsync(factory, "refresh: send client", Refresh(refreshToken, ("client_id", BitwardenClient.Send)));
    }

    private async Task RecordClientCredentialsAsync(IdentityApplicationFactory factory, User user)
    {
        var userClient = $"user.{user.Id}";
        await PostAsync(factory, "user API key", Machine(userClient, user.ApiKey, "api", _device));
        await PostAsync(factory, "user API key: no scope", Machine(userClient, user.ApiKey, null, _device));
        await PostAsync(factory, "user API key: scope offline_access",
            Machine(userClient, user.ApiKey, "api offline_access", _device));
        await PostAsync(factory, "user API key: no device", Machine(userClient, user.ApiKey, "api"));
        await PostAsync(factory, "user API key: wrong secret", Machine(userClient, "nonsense", "api", _device));
        await PostAsync(factory, "user API key: no secret", Machine(userClient, null, "api", _device));
        await PostAsync(factory, "user API key: secret too long",
            Machine(userClient, new string('a', 300), "api", _device));
        await PostAsync(factory, "user API key: unknown user", Machine($"user.{Guid.NewGuid()}", "nonsense", "api", _device));
        await PostAsync(factory, "user API key: password grant", Password(("client_id", userClient),
            ("client_secret", user.ApiKey)));
        await PostAsync(factory, "user API key: basic authentication", Machine(null, null, "api", _device),
            basic: $"{userClient}:{user.ApiKey}");
        await PostAsync(factory, "user API key: basic authentication with the wrong secret",
            Machine(null, null, "api", _device), basic: $"{userClient}:nonsense");
        await PostAsync(factory, "user API key: basic authentication that is not base64",
            Machine(null, null, "api", _device), basic: null, rawAuthorization: "Basic !!!");

        var organizations = factory.Services.GetRequiredService<IOrganizationRepository>();
        var organization = await organizations.CreateAsync(new Organization
        {
            Name = "Contract Org",
            BillingEmail = "billing@example.com",
            Plan = "Enterprise",
            PlanType = PlanType.EnterpriseAnnually,
            Enabled = true,
            UseApi = true,
        });
        var organizationKey = new OrganizationApiKey
        {
            OrganizationId = organization.Id,
            ApiKey = "organization-api-key",
            Type = OrganizationApiKeyType.Default,
            RevisionDate = DateTime.UtcNow,
        };
        organizationKey.SetNewId();
        await factory.Services.GetRequiredService<IOrganizationApiKeyRepository>().CreateAsync(organizationKey);
        var organizationClient = $"organization.{organization.Id}";
        await PostAsync(factory, "organization API key",
            Machine(organizationClient, organizationKey.ApiKey, "api.organization"));
        await PostAsync(factory, "organization API key: scope of another client",
            Machine(organizationClient, organizationKey.ApiKey, "api"));
        organization.Enabled = false;
        await organizations.ReplaceAsync(organization);
        await PostAsync(factory, "organization API key: organization disabled",
            Machine(organizationClient, organizationKey.ApiKey, "api.organization"));

        var installation = new Installation { Email = "admin@example.com", Enabled = true, Key = InstallationKey };
        installation.SetNewId();
        await factory.Services.GetRequiredService<IInstallationRepository>().CreateAsync(installation);
        await PostAsync(factory, "installation",
            Machine($"installation.{installation.Id}", InstallationKey, "api.push api.licensing"));
        await PostAsync(factory, "installation: no scope",
            Machine($"installation.{installation.Id}", InstallationKey, null));
    }

    private async Task RecordOtherGrantsAsync(IdentityApplicationFactory factory)
    {
        await PostAsync(factory, "send: no send id", new()
        {
            ["grant_type"] = "send_access",
            ["client_id"] = BitwardenClient.Send,
            ["scope"] = "api.send.access",
        });
        await PostAsync(factory, "send: unknown send", new()
        {
            ["grant_type"] = "send_access",
            ["client_id"] = BitwardenClient.Send,
            ["scope"] = "api.send.access",
            ["send_id"] = CoreHelpers.Base64UrlEncode(Guid.NewGuid().ToByteArray()),
        });
        await PostAsync(factory, "passkey: no token", Password(("grant_type", "webauthn")));
        await PostAsync(factory, "passkey: invalid token",
            Password(("grant_type", "webauthn"), ("token", "nonsense"), ("deviceResponse", "{}")));
    }

    private async Task RecordAuthorizationCodeAsync(IdentityApplicationFactory factory, User user)
    {
        var cookies = await SignInThroughSsoCallbackAsync(factory, user);
        var verifier = new string('v', 64);
        var redirectUri = RedirectUri(factory);

        var authorize = await AuthorizeAsync(factory, Authorize(factory, verifier), cookies);
        await RecordAsync("authorize: signed in", authorize);
        var code = QueryHelpers.ParseQuery(new Uri(authorize.Response.Headers.Location.ToString()).Query)["code"].ToString();

        Dictionary<string, string?> Code(params (string Key, string? Value)[] changes) => With(new(_device)
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = BitwardenClient.Web,
            ["code"] = code,
            ["code_verifier"] = verifier,
            ["redirect_uri"] = redirectUri,
        }, changes);

        await PostAsync(factory, "code: wrong verifier", Code(("code_verifier", new string('x', 64))));
        await PostAsync(factory, "code: no verifier", Code(("code_verifier", null)));
        await PostAsync(factory, "code: verifier too short", Code(("code_verifier", "v")));
        await PostAsync(factory, "code: wrong redirect", Code(("redirect_uri", "https://attacker.example")));
        await PostAsync(factory, "code: no redirect", Code(("redirect_uri", null)));
        await PostAsync(factory, "code: another client", Code(("client_id", BitwardenClient.Browser)));
        await PostAsync(factory, "code: unknown code", Code(("code", "nonsense")));
        await PostAsync(factory, "code: no code", Code(("code", null)));
        await PostAsync(factory, "code: redeemed as a refresh token", Refresh(code));
        await PostAsync(factory, "code: redeemed", Code());

        await RecordAsync("authorize: fragment response mode",
            await AuthorizeAsync(factory, Authorize(factory, verifier, ("response_mode", "fragment")), cookies));
        await RecordAsync("authorize: prompt none, signed out",
            await AuthorizeAsync(factory, Authorize(factory, verifier, ("prompt", "none"))));
    }

    private async Task RecordAuthorizeErrorsAsync(IdentityApplicationFactory factory)
    {
        var verifier = new string('v', 64);
        async Task Record(string name, params (string Key, string? Value)[] changes) =>
            await RecordAsync($"authorize: {name}",
                await AuthorizeAsync(factory, Authorize(factory, verifier, changes)));

        await Record("signed out", ("domain_hint", "org"));
        await Record("unknown client", ("client_id", "nonsense"));
        await Record("client without the code grant", ("client_id", BitwardenClient.Send));
        await Record("unregistered redirect", ("redirect_uri", "https://attacker.example"));
        await Record("no redirect", ("redirect_uri", null));
        await Record("no code challenge", ("code_challenge", null), ("code_challenge_method", null));
        await Record("plain code challenge", ("code_challenge", verifier), ("code_challenge_method", "plain"));
        await Record("token response type", ("response_type", "token"));
        await Record("scope of another client", ("scope", "api.push"));
    }

    private async Task RecordUnusedEndpointsAsync(IdentityApplicationFactory factory)
    {
        await RecordAsync("discovery: keys", await factory.Server.GetAsync("/.well-known/openid-configuration/jwks"));
        foreach (var path in new[]
        {
            "introspect", "revocation", "userinfo", "endsession", "checksession", "par", "deviceauthorization", "ciba",
        })
        {
            var context = await factory.Server.PostAsync($"/connect/{path}", Form([]));
            _actual[$"endpoint: {path}"] = new JsonObject { ["status"] = context.Response.StatusCode };
        }
    }

    private static readonly Dictionary<string, string?> _device = new()
    {
        ["deviceType"] = "3",
        ["deviceIdentifier"] = IdentityApplicationFactory.DefaultDeviceIdentifier,
        ["deviceName"] = "firefox",
    };

    private static Dictionary<string, string?> Password(params (string Key, string? Value)[] changes) => With(new(_device)
    {
        ["scope"] = "api offline_access",
        ["client_id"] = BitwardenClient.Web,
        ["grant_type"] = "password",
        ["username"] = DefaultUsername,
        ["password"] = DefaultPassword,
    }, changes);

    private static Dictionary<string, string?> Refresh(string? token, params (string Key, string? Value)[] changes) => With(new()
    {
        ["grant_type"] = "refresh_token",
        ["client_id"] = BitwardenClient.Web,
        ["refresh_token"] = token,
    }, changes);

    private static Dictionary<string, string?> Machine(string? clientId, string? secret, string? scope,
        Dictionary<string, string?>? device = null) => new(device ?? [])
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clientId,
            ["client_secret"] = secret,
            ["scope"] = scope,
        };

    private static Dictionary<string, string?> Authorize(IdentityApplicationFactory factory, string verifier,
        params (string Key, string? Value)[] changes) => With(new()
        {
            ["client_id"] = BitwardenClient.Web,
            ["redirect_uri"] = RedirectUri(factory),
            ["response_type"] = "code",
            ["scope"] = "api offline_access",
            ["state"] = "test-state",
            ["code_challenge"] = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
        }, changes);

    private static Dictionary<string, string?> With(Dictionary<string, string?> values,
        (string Key, string? Value)[] changes)
    {
        foreach (var (key, value) in changes)
        {
            values[key] = value;
        }
        return values;
    }

    private static string RedirectUri(IdentityApplicationFactory factory) =>
        $"{factory.Services.GetRequiredService<GlobalSettings>().BaseServiceUri.Vault}/sso-connector.html";

    private static FormUrlEncodedContent Form(Dictionary<string, string?> values) =>
        new(values.Where(p => p.Value is not null).Select(p => KeyValuePair.Create(p.Key, p.Value!)));

    private static async Task<string> SignInThroughSsoCallbackAsync(IdentityApplicationFactory factory, User user)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user.Id.ToString())], "External"));
        var (name, value) = await ExternalCookieTestHelpers.SignInCookieAsync(factory.Services,
            factory.GetIdentityExternalScheme(), principal, new AuthenticationProperties
            {
                Items = { { "scheme", "sso" }, { "return_url", "~/" }, { "organizationId", Guid.NewGuid().ToString() } },
            });
        var callback = await factory.GetSsoExternalCallbackAsync(name, value);
        return string.Join("; ", SetCookieHeaderValue.ParseList(callback.Response.Headers.SetCookie.ToArray()!)
            .Where(c => !string.IsNullOrEmpty(c.Value.ToString()))
            .Select(c => $"{c.Name}={c.Value}"));
    }

    private static Task<HttpContext> AuthorizeAsync(IdentityApplicationFactory factory,
        Dictionary<string, string?> parameters, string? cookies = null) =>
        factory.Server.GetAsync("/connect/authorize", httpContext =>
        {
            httpContext.Request.QueryString = QueryString.Create(parameters.Where(p => p.Value is not null));
            if (cookies is not null)
            {
                httpContext.Request.Headers.Cookie = cookies;
            }
        });

    private async Task<JsonElement> PostAsync(IdentityApplicationFactory factory, string name,
        Dictionary<string, string?> form, string? basic = null, string? rawAuthorization = null)
    {
        var authorization = rawAuthorization ??
            (basic is null ? null : $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes(basic))}");
        var context = await factory.Server.PostAsync("/connect/token", Form(form), httpContext =>
        {
            if (authorization is not null)
            {
                httpContext.Request.Headers.Authorization = authorization;
            }
        });
        return await RecordAsync(name, context);
    }

    private async Task<JsonElement> RecordAsync(string name, HttpContext context)
    {
        using var reader = new StreamReader(context.Response.Body);
        var text = await reader.ReadToEndAsync();
        var entry = new JsonObject { ["status"] = context.Response.StatusCode };
        foreach (var header in new[] { "Content-Type", "Cache-Control", "Pragma", "WWW-Authenticate", "Location" })
        {
            if (context.Response.Headers.TryGetValue(header, out var value))
            {
                entry[header] = Scrub(value.ToString());
            }
        }

        JsonElement body = default;
        if (text.StartsWith('{'))
        {
            using var document = JsonDocument.Parse(text);
            body = document.RootElement.Clone();
            entry["body"] = Normalize(body);
        }
        else if (text.Length > 0)
        {
            entry["body"] = "<not JSON>";
        }
        _actual.Add(name, entry);
        return body;
    }

    private static JsonNode? Normalize(JsonElement element, string? key = null)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var issuedAt = element.TryGetProperty("iat", out var iat) ? iat.GetInt64() : (long?)null;
                var result = new JsonObject();
                foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    result[property.Name] = issuedAt is { } start && property.Name is "exp" or "nbf" or "iat" or "auth_time"
                        ? property.Name == "auth_time" ? "<time>" : $"iat+{property.Value.GetInt64() - issuedAt}"
                        : Normalize(property.Value, property.Name);
                }
                return result;
            case JsonValueKind.Array:
                return new JsonArray([.. element.EnumerateArray().Select(item => Normalize(item, key))]);
            case JsonValueKind.String:
                var text = element.GetString()!;
                return key switch
                {
                    "access_token" => new JsonObject
                    {
                        ["header"] = DecodeSegment(text, 0),
                        ["payload"] = DecodeSegment(text, 1),
                    },
                    "refresh_token" or "jti" or "kid" or "n" or "TwoFactorToken" or "sstamp" or "sid" => "<value>",
                    _ => Scrub(text),
                };
            default:
                return JsonNode.Parse(element.GetRawText());
        }
    }

    private static JsonNode? DecodeSegment(string jwt, int index)
    {
        using var segment = JsonDocument.Parse(Base64Url.DecodeFromChars(jwt.Split('.')[index]));
        return Normalize(segment.RootElement);
    }

    private static string Scrub(string text) => CodePattern().Replace(ErrorIdPattern().Replace(
        GuidPattern().Replace(text, "<guid>"), "errorId=<value>"), "code=<value>");

    [GeneratedRegex("[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidPattern();

    [GeneratedRegex("errorId=[^&]*")]
    private static partial Regex ErrorIdPattern();

    [GeneratedRegex("(?<=[?&#])code=[^&]*")]
    private static partial Regex CodePattern();
}
