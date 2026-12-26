using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Enums;
using Bit.Core.Auth.Models.Api.Request.Accounts;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Auth.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Bit.Core.Settings;
using Bit.IntegrationTestCommon.Factories;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using AuthenticationSchemes = Bit.Core.Auth.IdentityServer.AuthenticationSchemes;

namespace Bit.Identity.IntegrationTest.Sso;

/// <summary>
/// Signs in with Microsoft from start to finish: the same requests that the web app and a browser make.
/// </summary>
public sealed class MicrosoftSignInTests : IAsyncLifetime
{
    private const string Domain = "acme.example";
    private const string Email = "alice@" + Domain;
    private const string Verifier = "verifier-that-is-long-enough-for-the-pkce-rules-12345";
    private const string FailedLocation = "/sso/Failed?reason=MicrosoftFailed";

    private readonly FakeMicrosoft _microsoft = new();
    private readonly IdentityApplicationFactory _factory = new();
    private readonly Guid _tenantId = Guid.NewGuid();
    private HttpClient _browser = null!;
    private User _user = null!;
    private Organization _organization = null!;
    private OrganizationUser _member = null!;

    public async Task InitializeAsync()
    {
        _factory.UpdateConfiguration("globalSettings:microsoftSso:clientId", FakeMicrosoft.ClientId);
        _factory.UpdateConfiguration("globalSettings:microsoftSso:clientSecret", FakeMicrosoft.ClientSecret);
        _factory.ConfigureServices(services => services.Configure<OpenIdConnectOptions>(
            AuthenticationSchemes.IdentitySsoOidc, options => options.BackchannelHttpHandler = _microsoft));

        _user = await RegisterAsync(Email);
        _organization = await _factory.GetService<IOrganizationRepository>().CreateAsync(new Organization
        {
            Name = "Acme",
            BillingEmail = Email,
            Plan = "Enterprise",
            Identifier = Domain,
            Enabled = true,
            UseSso = true,
        });
        _member = await AddMemberAsync(_user);
        var domain = new OrganizationDomain { OrganizationId = _organization.Id, DomainName = Domain, Txt = "txt" };
        domain.SetVerifiedDate();
        await _factory.GetService<IOrganizationDomainRepository>().CreateAsync(domain);
        var config = new SsoConfig { OrganizationId = _organization.Id, Enabled = true };
        config.SetData(new SsoConfigurationData { ConfigType = SsoType.OpenIdConnect, MicrosoftTenantId = _tenantId });
        await _factory.GetService<ISsoConfigRepository>().CreateAsync(config);

        _microsoft.Claims["tid"] = _tenantId.ToString();
        _microsoft.Claims["oid"] = Guid.NewGuid().ToString();
        _microsoft.Claims["sub"] = "pairwise-subject";
        _microsoft.Claims["acct"] = 0;
        _microsoft.Claims["preferred_username"] = Email;
        _browser = CreateBrowser();
    }

    public Task DisposeAsync()
    {
        _browser.Dispose();
        _factory.Dispose();
        _microsoft.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task SignIn_Member_GetsTokenForTheirAccount()
    {
        var subject = await SignInAsync();

        Assert.Equal(_user.Id, subject);
        Assert.Equal(FakeMicrosoft.Code, _microsoft.TokenRequest["code"]);
        Assert.Equal(FakeMicrosoft.ClientSecret, _microsoft.TokenRequest["client_secret"]);
        Assert.NotEmpty(_microsoft.TokenRequest["code_verifier"]);
        var link = await _factory.GetService<ISsoUserRepository>()
            .GetByUserIdOrganizationIdAsync(_organization.Id, _user.Id);
        Assert.Equal($"{_microsoft.Claims["tid"]}.{_microsoft.Claims["oid"]}", link!.ExternalId);
    }

    [Fact]
    public async Task SignIn_Again_FollowsTheMicrosoftAccountAndNotTheAddress()
    {
        await SignInAsync();
        var other = await RegisterAsync("bob@" + Domain);
        await AddMemberAsync(other);
        _microsoft.Claims["preferred_username"] = other.Email;

        Assert.Equal(_user.Id, await SignInAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SignIn_ByEmailClaim_OnlyWhenMicrosoftVerifiedTheDomain(bool verified)
    {
        _microsoft.Claims["preferred_username"] = "alice@acme.onmicrosoft.example";
        _microsoft.Claims["email"] = Email;
        _microsoft.Claims["xms_edov"] = verified;

        if (verified)
        {
            Assert.Equal(_user.Id, await SignInAsync());
        }
        else
        {
            await AssertRefusedAsync("There is no JAM Vault account");
        }
    }

    /// <summary>
    /// A business cannot take over an account by adding a stranger's address to its own tenant.
    /// </summary>
    [Fact]
    public async Task SignIn_AddressOutsideTheVerifiedDomain_Refused()
    {
        var victim = await RegisterAsync("victim@other.example");
        await AddMemberAsync(victim);
        _microsoft.Claims["preferred_username"] = victim.Email;

        await AssertRefusedAsync("not on a domain that your organization has verified");
    }

    [Fact]
    public async Task SignIn_OtherTenant_Refused()
    {
        _microsoft.Claims["tid"] = Guid.NewGuid().ToString();

        await AssertRefusedAsync("does not belong to your organization");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public async Task SignIn_GuestOrUnknownStatus_Refused(int? accountStatus)
    {
        _microsoft.Claims.Remove("acct");
        if (accountStatus is { } status)
        {
            _microsoft.Claims["acct"] = status;
        }

        await AssertRefusedAsync("does not belong to your organization");
    }

    [Fact]
    public async Task SignIn_SuspendedAfterFirstSignIn_Refused()
    {
        await SignInAsync();
        _member.Status = OrganizationUserStatusType.Revoked;
        await _factory.GetService<IOrganizationUserRepository>().ReplaceAsync(_member);

        await AssertRefusedAsync("not an active member");
    }

    [Theory]
    [InlineData("issuer of another tenant")]
    [InlineData("audience")]
    [InlineData("expired")]
    [InlineData("unknown key")]
    [InlineData("key of another tenant")]
    [InlineData("nonce")]
    public async Task SignIn_BadIdToken_Refused(string problem)
    {
        using var otherRsa = RSA.Create(2048);
        string? nonce = null;
        switch (problem)
        {
            case "issuer of another tenant":
                _microsoft.Issuer = $"https://login.microsoftonline.com/{Guid.NewGuid()}/v2.0";
                break;
            case "audience":
                _microsoft.Audience = Guid.NewGuid().ToString();
                break;
            case "expired":
                _microsoft.Expires = DateTime.UtcNow.AddMinutes(-10);
                break;
            case "unknown key":
                _microsoft.OtherKey = new RsaSecurityKey(otherRsa) { KeyId = "key-1" };
                break;
            case "key of another tenant":
                _microsoft.KeyIssuer = $"https://login.microsoftonline.com/{Guid.NewGuid()}/v2.0";
                break;
            case "nonce":
                nonce = "nonce-of-another-sign-in";
                break;
        }

        var response = await SendToMicrosoftAndBackAsync(_browser, nonce);

        // The token was fetched, so it is the check of the token that refused it
        Assert.NotEmpty(_microsoft.TokenRequest);
        Assert.Equal(FailedLocation, response.Headers.Location!.ToString());
        Assert.False(SetsCookie(response, AuthenticationSchemes.IdentityExternalCookie));
        var page = await _browser.GetAsync(response.Headers.Location);
        Assert.Contains("Microsoft did not complete the sign-in", await page.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Nobody can finish a sign-in that was started in another browser.
    /// </summary>
    [Fact]
    public async Task SignIn_FinishedInAnotherBrowser_Refused()
    {
        var challenge = await StartAsync(_browser);
        using var otherBrowser = CreateBrowser();

        var response = await PostBackAsync(otherBrowser, challenge);

        Assert.Equal(FailedLocation, response.Headers.Location!.ToString());
        Assert.Empty(_microsoft.TokenRequest);
    }

    [Fact]
    public async Task ExternalCallback_WithoutMicrosoft_Refused()
    {
        var response = await _browser.GetAsync("/sso/ExternalCallback");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("made-up")]
    public async Task Login_WithoutValidToken_Refused(string? ssoToken)
    {
        var response = await StartWithTokenAsync(_browser, ssoToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/connect/authorize?client_id=web")]
    [InlineData("")]
    public async Task Login_OtherReturnUrl_Refused(string returnUrl)
    {
        var response = await _browser.GetAsync(QueryHelpers.AddQueryString("/sso/Login", "returnUrl", returnUrl));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Login_AsksMicrosoftOnlyWhoThePersonIs()
    {
        var query = await StartAsync(_browser);

        Assert.Equal(FakeMicrosoft.ClientId, query["client_id"]);
        Assert.Equal("openid profile email", query["scope"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("select_account", query["prompt"]);
        Assert.Equal("https://localhost/signin-microsoft", query["redirect_uri"]);
    }

    [Theory]
    [InlineData("unknown.example")]
    [InlineData("")]
    public async Task PreValidate_NotAvailable_BadRequest(string identifier)
    {
        var response = await _browser.GetAsync($"/sso/prevalidate?domainHint={identifier}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEmpty(body.GetProperty("message").GetString()!);
    }

    [Fact]
    public async Task Server_WithoutAppRegistration_StillWorks()
    {
        using var factory = new IdentityApplicationFactory();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/.well-known/openid-configuration")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync($"/sso/prevalidate?domainHint={Domain}")).StatusCode);
    }

    private async Task AssertRefusedAsync(string message)
    {
        using var browser = CreateBrowser();
        var response = await SendToMicrosoftAndBackAsync(browser);
        Assert.Equal("/sso/ExternalCallback", response.Headers.Location!.ToString());

        var page = await browser.GetAsync(response.Headers.Location);

        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        Assert.Contains(message, await page.Content.ReadAsStringAsync());
        Assert.False(SetsCookie(page, AuthenticationSchemes.IdentityLoginCookie));

        // The answer from Microsoft cannot be used again
        var again = await browser.GetAsync(response.Headers.Location);
        Assert.Contains("Microsoft did not complete the sign-in", await again.Content.ReadAsStringAsync());
    }

    private static bool SetsCookie(HttpResponseMessage response, string scheme) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) &&
        cookies.Any(cookie => cookie.Contains(scheme, StringComparison.Ordinal) &&
            !cookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));

    /// <summary>Signs in with a new browser and returns the user id in the access token.</summary>
    private async Task<Guid> SignInAsync()
    {
        using var browser = CreateBrowser();
        var response = await SendToMicrosoftAndBackAsync(browser);
        while (response.Headers.Location is { } location &&
            !location.ToString().StartsWith(RedirectUri, StringComparison.Ordinal))
        {
            response = await browser.GetAsync(location);
        }
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var query = QueryHelpers.ParseQuery(response.Headers.Location!.Query);
        Assert.Equal("app-state", query["state"]);

        var token = await browser.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = "web",
            ["code"] = query["code"].ToString(),
            ["code_verifier"] = Verifier,
            ["redirect_uri"] = RedirectUri,
            ["deviceType"] = "10",
            ["deviceIdentifier"] = IdentityApplicationFactory.DefaultDeviceIdentifier,
            ["deviceName"] = "firefox",
        }));
        var body = await token.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(token.IsSuccessStatusCode, body.ToString());
        var payload = body.GetProperty("access_token").GetString()!.Split('.')[1];
        using var claims = JsonDocument.Parse(WebEncoders.Base64UrlDecode(payload));
        return claims.RootElement.GetProperty("sub").GetGuid();
    }

    private async Task<HttpResponseMessage> SendToMicrosoftAndBackAsync(HttpClient browser, string? nonce = null)
    {
        var challenge = await StartAsync(browser);
        _microsoft.Claims["nonce"] = nonce ?? challenge["nonce"];
        return await PostBackAsync(browser, challenge);
    }

    private static Task<HttpResponseMessage> PostBackAsync(HttpClient browser, Dictionary<string, string> challenge) =>
        browser.PostAsync("/signin-microsoft", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = FakeMicrosoft.Code,
            ["state"] = challenge["state"],
        }));

    /// <summary>Returns the parameters that the browser takes to Microsoft.</summary>
    private async Task<Dictionary<string, string>> StartAsync(HttpClient browser)
    {
        var preValidate = await browser.GetFromJsonAsync<JsonElement>($"/sso/prevalidate?domainHint={Domain}");
        var response = await StartWithTokenAsync(browser, preValidate.GetProperty("token").GetString());

        Assert.StartsWith("https://login.microsoftonline.com/organizations/oauth2/v2.0/authorize",
            response.Headers.Location!.ToString());
        return QueryHelpers.ParseQuery(response.Headers.Location.Query)
            .ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
    }

    private async Task<HttpResponseMessage> StartWithTokenAsync(HttpClient browser, string? ssoToken)
    {
        var parameters = new Dictionary<string, string?>
        {
            ["client_id"] = "web",
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "api offline_access",
            ["state"] = "app-state",
            ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier))),
            ["code_challenge_method"] = "S256",
            ["response_mode"] = "query",
            ["domain_hint"] = Domain,
            ["ssoToken"] = ssoToken,
        };
        var authorize = await browser.GetAsync(QueryHelpers.AddQueryString("/connect/authorize", parameters));
        return await browser.GetAsync(authorize.Headers.Location);
    }

    private string RedirectUri => $"{_factory.GetService<GlobalSettings>().BaseServiceUri.Vault}/sso-connector.html";

    private HttpClient CreateBrowser() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true,
    });

    private Task<User> RegisterAsync(string email) =>
        _factory.RegisterNewIdentityFactoryUserAsync(new RegisterFinishRequestModel
        {
            Email = email,
            UserAsymmetricKeys = new KeysRequestModel
            {
                PublicKey = "public-key",
                EncryptedPrivateKey = "encrypted-private-key",
            },
        });

    private Task<OrganizationUser> AddMemberAsync(User user) =>
        _factory.GetService<IOrganizationUserRepository>().CreateAsync(new OrganizationUser
        {
            OrganizationId = _organization.Id,
            UserId = user.Id,
            Status = OrganizationUserStatusType.Confirmed,
            Type = OrganizationUserType.User,
        });
}
