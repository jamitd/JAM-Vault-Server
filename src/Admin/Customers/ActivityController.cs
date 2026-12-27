using Bit.Admin.Enums;
using Bit.Admin.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Admin.Customers;

[Authorize]
public class ActivityController(IActivityReader activityReader, TimeProvider timeProvider) : Controller
{
    private const int _pageSize = 50;

    [RequirePermission(Permission.AdminActivity_View)]
    public async Task<IActionResult> Index(int page = 1)
    {
        page = Math.Clamp(page, 1, 10_000);
        var lines = await activityReader.ReadAsync((page - 1) * _pageSize, _pageSize + 1);
        return View(new ActivityListModel(
            lines.Take(_pageSize).ToList(), page, lines.Count > _pageSize, timeProvider.GetUtcNow().UtcDateTime));
    }
}
