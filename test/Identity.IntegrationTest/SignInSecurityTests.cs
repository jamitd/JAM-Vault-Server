using System.Collections.Concurrent;
using System.Text.Json;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Repositories;
using Bit.Identity.IdentityServer.SignIn;
using Bit.Identity.IntegrationTest.Helpers;
using Bit.Infrastructure.EntityFramework.Repositories;
using Bit.IntegrationTestCommon;
using Bit.IntegrationTestCommon.Factories;
using Bit.Test.Common.Helpers;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using static Bit.Identity.IntegrationTest.Helpers.PasswordGrantTestHelpers;

#nullable enable

namespace Bit.Identity.IntegrationTest;

/// <summary>
/// Security properties of the whole sign-in service that no single grant shows.
/// </summary>
public class SignInSecurityTests
{
    [Fact]
    public async Task EverySignIn_AtTheMostDetailedLogLevel_LogsNoSecret()
    {
        const string wrongPassword = "a_wrong_password_hash";
        const string clientSecret = "a_client_secret";
        const string wrongRefreshToken = "a_wrong_refresh_token";
        var verifier = new string('v', 64);
        var recorder = new RecordingLoggerProvider();
        using var factory = CreateLoggingFactory(recorder);
        var (user, accessToken, refreshToken) = await RegisterAndLoginWithPasswordAsync(factory);
        var code = await factory.GetSsoAuthorizationCodeAsync(user.Id, user.Email, Guid.NewGuid(), verifier);

        await PostAsync(factory, Password(DefaultPassword));
        await PostAsync(factory, Password(wrongPassword));
        await PostAsync(factory, Refresh(refreshToken));
        await PostAsync(factory, Refresh(wrongRefreshToken));
        await PostAsync(factory, new()
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = $"user.{user.Id}",
            ["client_secret"] = clientSecret,
            ["scope"] = "api",
        });
        await PostAsync(factory, new()
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = SsoAuthorizationCodeTestHelpers.ClientId,
            ["code"] = code,
            ["code_verifier"] = verifier,
            ["redirect_uri"] = SsoAuthorizationCodeTestHelpers.RedirectUri,
            ["deviceIdentifier"] = IdentityApplicationFactory.DefaultDeviceIdentifier,
            ["deviceName"] = DefaultDeviceName,
            ["deviceType"] = ((int)DefaultDeviceType).ToString(),
        });

        // Makes sure that the recorder hears the server at all.
        Assert.NotEmpty(recorder.Messages);
        foreach (var secret in new[]
        {
            DefaultPassword, wrongPassword, clientSecret, accessToken, refreshToken, wrongRefreshToken, code, verifier,
        })
        {
            Assert.DoesNotContain(recorder.Messages, message => message.Contains(secret, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("grant_type")]
    [InlineData("client_id")]
    [InlineData("client_secret")]
    [InlineData("scope")]
    [InlineData("username")]
    [InlineData("password")]
    [InlineData("refresh_token")]
    [InlineData("code")]
    [InlineData("code_verifier")]
    [InlineData("redirect_uri")]
    public async Task TokenRequest_WithARepeatedParameter_IsRefused(string name)
    {
        using var factory = new IdentityApplicationFactory();
        await RegisterUserAsync(factory);
        var form = Password(DefaultPassword).Append(new("client_secret", "unneeded")).ToList();
        var value = form.Find(pair => pair.Key == name).Value ?? "value";
        form.RemoveAll(pair => pair.Key == name);
        form.AddRange([new(name, value), new(name, value)]);
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/connect/token", new FormUrlEncodedContent(form));

        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(StatusCodes.Status400BadRequest, (int)response.StatusCode);
        Assert.Contains("invalid_request", body);
        Assert.DoesNotContain("access_token", body);
    }

    [Fact]
    public async Task RefreshToken_IsNotReadableInTheDatabase()
    {
        using var factory = new IdentityApplicationFactory();
        var (user, _, refreshToken) = await RegisterAndLoginWithPasswordAsync(factory);

        var database = factory.GetDatabaseContext();
        var grant = Assert.Single(database.Grants.Where(g => g.Type == SignInGrantTypes.RefreshToken));

        Assert.Equal(user.Id.ToString(), grant.SubjectId);
        Assert.DoesNotContain(refreshToken, grant.Key);
        Assert.DoesNotContain(refreshToken, grant.Data);
        Assert.DoesNotContain(user.Email, grant.Data);
        await AssertRefusedAsync(factory, Refresh(grant.Key));
        await AssertRefusedAsync(factory, Refresh(grant.Data));
    }

    [Fact]
    public async Task AccessToken_SentAsRefreshToken_IsRefused()
    {
        using var factory = new IdentityApplicationFactory();
        var (_, accessToken, _) = await RegisterAndLoginWithPasswordAsync(factory);

        await AssertRefusedAsync(factory, Refresh(accessToken));
    }

    [Fact]
    public async Task AccessToken_IsSignedWithAPublishedKeyThatHasNoPrivatePart()
    {
        using var factory = new IdentityApplicationFactory();
        var (_, accessToken, _) = await RegisterAndLoginWithPasswordAsync(factory);
        using var client = factory.CreateClient();

        var keys = new JsonWebKeySet(await client.GetStringAsync(SignInEndpoints.SigningKeys));

        Assert.All(keys.Keys, key => Assert.False(key.HasPrivateKey));
        var parameters = new TokenValidationParameters
        {
            ValidIssuer = "http://localhost",
            ValidateAudience = false,
            ValidTypes = ["at+jwt"],
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            IssuerSigningKeys = keys.GetSigningKeys(),
        };
        Assert.True((await new JsonWebTokenHandler().ValidateTokenAsync(accessToken, parameters)).IsValid);
        var payloadStart = accessToken.IndexOf('.') + 1;
        var changed = accessToken[..payloadStart]
            + WebEncoders.Base64UrlEncode("""{"sub":"somebody-else"}"""u8)
            + accessToken[accessToken.LastIndexOf('.')..];
        Assert.False((await new JsonWebTokenHandler().ValidateTokenAsync(changed, parameters)).IsValid);
    }

    [Fact]
    public async Task SelfHosted_AnswersUnderTheIdentityPath()
    {
        using var factory = new IdentityApplicationFactory();
        factory.UpdateConfiguration("globalSettings:selfHosted", "true");
        factory.UpdateConfiguration("globalSettings:installation:id", Guid.NewGuid().ToString());
        factory.UpdateConfiguration("globalSettings:installation:key", "installation-key");
        await RegisterUserAsync(factory);
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/identity/connect/token",
            new FormUrlEncodedContent(Password(DefaultPassword)));

        Assert.True(response.IsSuccessStatusCode);
        using var configuration = JsonDocument.Parse(
            await client.GetStringAsync("/identity" + SignInEndpoints.Configuration));
        Assert.Equal("http://localhost", configuration.RootElement.GetProperty("issuer").GetString());
        Assert.DoesNotContain("/identity/identity", configuration.RootElement.GetRawText());
    }

    private static Dictionary<string, string> Password(string password) => new()
    {
        ["grant_type"] = "password",
        ["client_id"] = "web",
        ["scope"] = "api offline_access",
        ["username"] = DefaultUsername,
        ["password"] = password,
        ["deviceIdentifier"] = IdentityApplicationFactory.DefaultDeviceIdentifier,
        ["deviceName"] = DefaultDeviceName,
        ["deviceType"] = ((int)DefaultDeviceType).ToString(),
    };

    private static Dictionary<string, string> Refresh(string refreshToken) => new()
    {
        ["grant_type"] = "refresh_token",
        ["client_id"] = "web",
        ["refresh_token"] = refreshToken,
    };

    private static async Task<HttpResponseMessage> PostAsync(IdentityApplicationFactory factory,
        Dictionary<string, string> form)
    {
        using var client = factory.CreateClient();
        return await client.PostAsync("/connect/token", new FormUrlEncodedContent(form));
    }

    private static async Task AssertRefusedAsync(IdentityApplicationFactory factory, Dictionary<string, string> form)
    {
        var response = await PostAsync(factory, form);
        Assert.Equal(StatusCodes.Status400BadRequest, (int)response.StatusCode);
        Assert.Contains("invalid_grant", await response.Content.ReadAsStringAsync());
    }

    private static IdentityApplicationFactory CreateLoggingFactory(RecordingLoggerProvider recorder)
    {
        var factory = new IdentityApplicationFactory();
        factory.ConfigureServices(services =>
        {
            services.RemoveAll<ILoggerFactory>();
            services.RemoveAll<ILoggerProvider>();
            services.AddSingleton<ILoggerFactory, LoggerFactory>();
            services.AddSingleton<ILoggerProvider>(recorder);
            services.Configure<LoggerFilterOptions>(options =>
            {
                options.Rules.Clear();
                options.MinLevel = LogLevel.Trace;
            });
        });
        return factory;
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose() { }
    }
}
