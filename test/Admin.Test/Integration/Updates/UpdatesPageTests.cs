using System.Net;
using Admin.Test.Integration.Factories;
using Bit.Core.Platform.AdminActivity;
using Bit.Test.Common.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace Admin.Test.Integration.Updates;

/// <summary>
/// Every test has its own host, because the updater's files are shared by everything that runs on one.
/// </summary>
public class UpdatesPageTests : IAsyncLifetime
{
    private const string NothingNew = """
        "available": null, "lastCheck": null, "lastUpdate": null
        """;
    private const string NewVersion = """
        "available": { "number": 12, "version": "2026.12.0-12", "built": "2026-12-26T02:00:00Z",
            "serverCommit": "cccc", "clientsCommit": "dddd" },
        "lastCheck": { "result": "ok", "at": "2026-12-26T03:00:00Z" },
        "lastUpdate": { "result": "rolled-back", "version": "2026.12.0-11", "at": "2026-12-25T03:00:00Z" }
        """;

    private readonly AdminApplicationFactory _factory = new();

    [Fact]
    public async Task Index_NoUpdater_SaysSoAndOverviewStillOpens()
    {
        var client = await _factory.SignInAdminAsync();

        Assert.Contains("Automatic updates are not set up", await GetPageAsync(client, "/updates"));
        Assert.DoesNotContain("An update is ready", await GetPageAsync(client, "/"));
    }

    [Fact]
    public async Task Index_BrokenStatusFile_StillOpens()
    {
        await File.WriteAllTextAsync(Path.Combine(_factory.UpdatesFolder, "status.json"), "{ \"mode\": ");
        var client = await _factory.SignInAdminAsync();

        Assert.Contains("Automatic updates are not set up", await GetPageAsync(client, "/updates"));
        Assert.Contains("Overview", await GetPageAsync(client, "/"));
    }

    [Fact]
    public async Task Index_NotSignedIn_AsksToSignIn()
    {
        var response = await _factory.CreateClient().GetAsync("/updates/status");

        Assert.Equal("/login", response.RequestMessage?.RequestUri?.AbsolutePath);
    }

    [Fact]
    public async Task Check_LeavesRequestAndRecordsWhoAsked()
    {
        await WriteStatusAsync(NothingNew);
        var client = await _factory.SignInAdminAsync();

        var response = await AdminApplicationFactory.PostFormAsync(client, "/updates", "/updates/check", []);

        await Assert.SuccessResponseAsync(response);
        Assert.Equal("check", await ReadRequestAsync());
        Assert.Equal(AdminActivityType.ServerUpdateCheckRequested, (await GetLastActivityAsync()).Type);
    }

    [Fact]
    public async Task Install_UpdateReady_LeavesRequestWithoutNamingAVersion()
    {
        await WriteStatusAsync(NewVersion);
        var client = await _factory.SignInAdminAsync();

        Assert.Contains("An update is ready", await GetPageAsync(client, "/"));
        var page = await GetPageAsync(client, "/updates");
        Assert.Contains("Install version 2026.12.0-12", page);
        Assert.Contains("Version 2026.12.0-11 did not work here", page);

        await Assert.SuccessResponseAsync(
            await AdminApplicationFactory.PostFormAsync(client, "/updates", "/updates/install", []));

        Assert.Equal("install", await ReadRequestAsync());
        var activity = await GetLastActivityAsync();
        Assert.Equal(AdminActivityType.ServerUpdateRequested, activity.Type);
        Assert.Equal("Version 2026.12.0-12", activity.Detail);
    }

    [Fact]
    public async Task Install_NothingToInstall_LeavesNoRequest()
    {
        await WriteStatusAsync(NothingNew);
        var client = await _factory.SignInAdminAsync();

        await AdminApplicationFactory.PostFormAsync(client, "/updates", "/updates/install", []);

        Assert.Null(await ReadRequestAsync());
    }

    [Fact]
    public async Task Check_UpdaterSilent_LeavesNoRequest()
    {
        await WriteStatusAsync(NothingNew, DateTimeOffset.UtcNow.AddMinutes(-10));
        var client = await _factory.SignInAdminAsync();

        Assert.Contains("Updater not running", await GetPageAsync(client, "/updates"));
        await AdminApplicationFactory.PostFormAsync(client, "/updates", "/updates/check", []);

        Assert.Null(await ReadRequestAsync());
    }

    [Fact]
    public async Task Check_WithoutAntiforgeryToken_IsRefused()
    {
        await WriteStatusAsync(NothingNew);
        var client = await _factory.SignInAdminAsync();

        var response = await client.PostAsync("/updates/check", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(await ReadRequestAsync());
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    private async Task WriteStatusAsync(string details, DateTimeOffset? heartbeat = null)
    {
        await File.WriteAllTextAsync(Path.Combine(_factory.UpdatesFolder, "heartbeat"),
            $"{(heartbeat ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds()}\n");
        await File.WriteAllTextAsync(Path.Combine(_factory.UpdatesFolder, "status.json"), $$"""
            { "format": 1, "mode": "test", "state": "idle",
              "installed": { "number": 10, "version": "2026.12.0-10", "built": "2026-12-25T02:00:00Z",
                  "serverCommit": "aaaa", "clientsCommit": "bbbb" },
              {{details}} }
            """);
    }

    private async Task<string?> ReadRequestAsync()
    {
        var file = Path.Combine(_factory.UpdatesFolder, "request");
        return File.Exists(file) ? await File.ReadAllTextAsync(file) : null;
    }

    private static async Task<string> GetPageAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        await Assert.SuccessResponseAsync(response);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private async Task<AdminActivity> GetLastActivityAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IAdminActivityRepository>().GetManyAsync(null, 0, 1)).First();
    }
}
