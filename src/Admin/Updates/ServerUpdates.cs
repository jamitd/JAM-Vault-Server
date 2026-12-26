using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Bit.Admin.Updates;

/// <summary>
/// Talks to the updater, which runs outside this service. The Admin Portal can only ask it to check or to install what it
/// found. The updater decides which version that is, so nothing here names one.
/// </summary>
public interface IServerUpdates
{
    /// <summary>
    /// Reads what the updater last reported. Null when this server has no updater, or it has not reported yet.
    /// </summary>
    Task<ServerUpdateStatus?> GetStatusAsync();

    /// <summary>
    /// Leaves a request for the updater. Returns false when there is no updater to read it.
    /// </summary>
    Task<bool> RequestAsync(ServerUpdateRequest request);
}

public enum ServerUpdateRequest
{
    Check,
    Install,
}

public record ServerRelease(int Number, string Version, DateTime Built, string ServerCommit, string ClientsCommit);

public record ServerUpdateCheck(string Result, DateTime At);

public record ServerUpdateResult(string Result, string Version, DateTime At);

/// <param name="Mode">"test" installs each night's version. "live" installs only versions approved on GitHub.</param>
/// <param name="State">What the updater is doing: idle, checking, installing or needs-attention.</param>
/// <param name="IsRunning">False when the updater has not been heard from for a few minutes.</param>
public record ServerUpdateStatus(
    string Mode,
    string State,
    ServerRelease? Installed,
    ServerRelease? Available,
    ServerUpdateCheck? LastCheck,
    ServerUpdateResult? LastUpdate,
    bool IsRunning = false)
{
    public bool IsBusy => IsRunning && State is "checking" or "installing";
}

public class ServerUpdates(
    IOptions<AdminSettings> adminSettings,
    TimeProvider timeProvider,
    ILogger<ServerUpdates> logger) : IServerUpdates
{
    private static readonly TimeSpan _silence = TimeSpan.FromMinutes(3);
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    private readonly AdminSettings.UpdateSettings _settings = adminSettings.Value.Updates;

    public async Task<ServerUpdateStatus?> GetStatusAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.StatusFolder))
        {
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(Path.Combine(_settings.StatusFolder, "status.json"));
            var status = JsonSerializer.Deserialize<ServerUpdateStatus>(json, _json);
            return status is null ? null : status with { IsRunning = await IsRunningAsync() };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.LogWarning(e, "The updater's status could not be read.");
            return null;
        }
    }

    public async Task<bool> RequestAsync(ServerUpdateRequest request)
    {
        if (string.IsNullOrWhiteSpace(_settings.RequestFolder) || !await IsRunningAsync())
        {
            return false;
        }

        try
        {
            // Moved into place, so that the updater never reads half a word.
            var file = Path.Combine(_settings.RequestFolder, "request");
            await File.WriteAllTextAsync($"{file}.new", request.ToString().ToLowerInvariant());
            File.Move($"{file}.new", file, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "The request for the updater could not be saved.");
            return false;
        }
    }

    private async Task<bool> IsRunningAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.StatusFolder))
        {
            return false;
        }

        try
        {
            var heartbeat = await File.ReadAllTextAsync(Path.Combine(_settings.StatusFolder, "heartbeat"));
            return long.TryParse(heartbeat, out var seconds)
                && timeProvider.GetUtcNow().ToUnixTimeSeconds() - seconds < _silence.TotalSeconds;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
