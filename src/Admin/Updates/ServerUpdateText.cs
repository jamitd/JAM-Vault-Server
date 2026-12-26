namespace Bit.Admin.Updates;

/// <summary>
/// The words for what the updater reports.
/// </summary>
public static class ServerUpdateText
{
    public static (string Style, string Label) GetState(ServerUpdateStatus status) => status switch
    {
        { IsRunning: false } => ("viewonly", "Updater not running"),
        { State: "checking" } => ("grace", "Checking"),
        { State: "installing" } => ("grace", "Installing"),
        { State: "needs-attention" } => ("viewonly", "Needs attention"),
        { Available: not null } => ("portal", "Update ready"),
        _ => ("active", "Up to date"),
    };

    public static string GetCheck(string result) => result == "ok"
        ? "Finished"
        : "Could not reach GitHub, or the version was not accepted";

    public static string GetUpdate(ServerUpdateResult update) => update.Result switch
    {
        "installed" => $"Version {update.Version} was installed",
        "rolled-back" => $"Version {update.Version} did not work here, so the version before it was put back",
        "interrupted" => $"The server stopped during the update to {update.Version}. Nothing was lost",
        "download-failed" => $"Version {update.Version} could not be downloaded",
        "backup-failed" => $"The backup did not work, so version {update.Version} was not installed",
        "restore-failed" => $"Version {update.Version} did not work, and putting the old version back failed too. "
            + "The backup is kept",
        _ => $"Version {update.Version}: {update.Result}",
    };

    public static string GetStamp(ServerUpdateStatus? status) => status is null
        ? ""
        : $"{status.State} {status.LastCheck?.At:O} {status.LastUpdate?.At:O}";
}
