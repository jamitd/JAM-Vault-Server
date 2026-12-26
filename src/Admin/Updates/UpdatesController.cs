using Bit.Admin.Enums;
using Bit.Admin.Services;
using Bit.Admin.Utilities;
using Bit.Core.Platform.AdminActivity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Admin.Updates;

public record ServerUpdatesModel(ServerUpdateStatus? Status, DateTime Now);

[Authorize]
[RequirePermission(Permission.Tools_ManageServerUpdates)]
public class UpdatesController(
    IServerUpdates serverUpdates,
    IAdminActivityLogger activityLogger,
    TimeProvider timeProvider) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() =>
        View(new ServerUpdatesModel(await serverUpdates.GetStatusAsync(), timeProvider.GetUtcNow().UtcDateTime));

    /// <summary>
    /// Read by the page while it waits. Says when something changed, so that the page can load again.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Status()
    {
        var status = await serverUpdates.GetStatusAsync();
        return Json(new
        {
            busy = status?.IsBusy ?? false,
            stamp = ServerUpdateText.GetStamp(status),
        });
    }

    [HttpPost]
    public Task<IActionResult> Check() =>
        RequestAsync(ServerUpdateRequest.Check, AdminActivityType.ServerUpdateCheckRequested, null);

    [HttpPost]
    public async Task<IActionResult> Install()
    {
        var available = (await serverUpdates.GetStatusAsync())?.Available;
        if (available is null)
        {
            TempData["Error"] = "There is no update to install. Check for updates first.";
            return RedirectToAction(nameof(Index));
        }

        return await RequestAsync(ServerUpdateRequest.Install, AdminActivityType.ServerUpdateRequested,
            $"Version {available.Version}");
    }

    private async Task<IActionResult> RequestAsync(ServerUpdateRequest request, AdminActivityType type, string? detail)
    {
        var stamp = ServerUpdateText.GetStamp(await serverUpdates.GetStatusAsync());
        if (!await serverUpdates.RequestAsync(request))
        {
            TempData["Error"] = "The updater is not running, so nothing was started.";
            return RedirectToAction(nameof(Index));
        }

        await activityLogger.LogAsync(type, AdminActivityTargetType.None, null, detail);
        // The page waits until the status is no longer the one from before the button was pressed.
        TempData["WaitingFrom"] = stamp;
        return RedirectToAction(nameof(Index));
    }
}
