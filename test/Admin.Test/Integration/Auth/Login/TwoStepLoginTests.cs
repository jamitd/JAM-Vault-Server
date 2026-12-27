using System.Net;
using System.Text.RegularExpressions;
using Admin.Test.Integration.Factories;
using Bit.Core.Platform.AdminActivity;
using Microsoft.Extensions.DependencyInjection;

namespace Admin.Test.Integration.Auth.Login;

public sealed class TwoStepLoginTests : IAsyncLifetime
{
    private readonly AdminApplicationFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Theory]
    [InlineData("/")]
    [InlineData("/customers")]
    [InlineData("/customers/add")]
    [InlineData("/activity")]
    [InlineData("/home/system")]
    [InlineData("/users")]
    [InlineData("/organizations")]
    public async Task EmailedLinkAlone_OpensNoPage(string url)
    {
        var client = _factory.CreateClient();
        await _factory.OpenEmailedLinkAsync(client);

        var response = await client.GetAsync(url);

        Assert.Equal("/login", response.RequestMessage?.RequestUri?.AbsolutePath);
    }

    [Theory]
    [InlineData("/customers", "/customers")]
    [InlineData("https://evil.example.com", "/")]
    [InlineData("//evil.example.com", "/")]
    public async Task SetUp_ThenContinuesToLocalPagesOnly(string returnUrl, string expected)
    {
        var client = _factory.CreateClient();

        var html = await AdminApplicationFactory.SetUpTwoStepAsync(
            client, await _factory.OpenEmailedLinkAsync(client, returnUrl));

        Assert.Contains($"href=\"{expected}\">I have saved it", html);
        Assert.Equal("/customers", (await client.GetAsync("/customers")).RequestMessage?.RequestUri?.AbsolutePath);
    }

    [Fact]
    public async Task SecondSignIn_AsksForCode_AndDoesNotOfferNewSetUp()
    {
        await _factory.SignInAdminAsync();
        var client = _factory.CreateClient();

        var page = await _factory.OpenEmailedLinkAsync(client);
        Assert.Equal("/login/two-step", page.RequestMessage?.RequestUri?.AbsolutePath);

        var setUp = await client.GetAsync("/login/two-step/set-up");
        Assert.Equal("/login/two-step", setUp.RequestMessage?.RequestUri?.AbsolutePath);

        var wrong = await PostCodeAsync(client, "/login/two-step", "000000");
        Assert.Contains("That code is not right", await wrong.Content.ReadAsStringAsync());
        Assert.Equal("/login", (await client.GetAsync("/")).RequestMessage?.RequestUri?.AbsolutePath);
    }

    [Fact]
    public async Task RecoveryCode_LeadsToNewSetUp_AndReplacesTheOldOne()
    {
        var first = _factory.CreateClient();
        var recoveryCode = ReadRecoveryCode(await AdminApplicationFactory.SetUpTwoStepAsync(
            first, await _factory.OpenEmailedLinkAsync(first)));

        var client = _factory.CreateClient();
        await _factory.OpenEmailedLinkAsync(client);
        var setUpPage = await PostCodeAsync(client, "/login/two-step/recover", recoveryCode);
        var newCode = ReadRecoveryCode(await AdminApplicationFactory.SetUpTwoStepAsync(client, setUpPage));

        Assert.NotEqual(recoveryCode, newCode);
        Assert.Equal("/", (await client.GetAsync("/")).RequestMessage?.RequestUri?.AbsolutePath);

        var types = (await _factory.Services.GetRequiredService<IAdminActivityRepository>().GetManyAsync(null, 0, 10))
            .Select(a => a.Type).ToList();
        Assert.Contains(AdminActivityType.RecoveryCodeUsed, types);
        Assert.Equal(2, types.Count(t => t == AdminActivityType.TwoStepSetUp));
        Assert.Equal(2, types.Count(t => t == AdminActivityType.SignedIn));
    }

    [Theory]
    [InlineData("/login/two-step")]
    [InlineData("/login/two-step/set-up")]
    [InlineData("/login/two-step/recover")]
    public async Task WithoutFirstStep_StartsAgain(string url)
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/login", response.RequestMessage?.RequestUri?.AbsolutePath);
    }

    private static Task<HttpResponseMessage> PostCodeAsync(HttpClient client, string url, string code) =>
        AdminApplicationFactory.PostFormAsync(client, url, url, new Dictionary<string, string> { ["Code"] = code });

    private static string ReadRecoveryCode(string html) =>
        Regex.Match(html, "recovery-code\">(?<code>[^<]+)<").Groups["code"].Value;
}
