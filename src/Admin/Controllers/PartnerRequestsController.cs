using Bit.Admin.Enums;
using Bit.Admin.Models;
using Bit.Admin.Utilities;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Admin.Controllers;

/// <summary>
/// Where JAM staff approve what the customer portal asked for, when no owner of the business can be reached.
/// </summary>
[Authorize]
[Route("portal-requests")]
public class PartnerRequestsController(
    IPartnerWaitingRequestsQuery waitingRequestsQuery,
    IApprovePartnerRequestByHandCommand approveByHandCommand) : Controller
{
    [HttpGet("")]
    [RequirePermission(Permission.Tools_ApprovePartnerRequests)]
    public async Task<IActionResult> Index() => View(new PartnerRequestsModel(await waitingRequestsQuery.GetAsync()));

    [HttpPost("{businessId}/{requestId}/approve")]
    [ValidateAntiForgeryToken]
    [RequirePermission(Permission.Tools_ApprovePartnerRequests)]
    public async Task<IActionResult> Approve(
        string businessId, string requestId, [FromForm] string? version, [FromForm] string? reason)
    {
        var result = await approveByHandCommand.ApproveAsync(businessId,
            new PartnerRequestAnswer(requestId, version ?? string.Empty), reason ?? string.Empty, User.Identity!.Name!);
        if (result.IsError)
        {
            TempData["Error"] = result.AsError.Message;
        }
        else
        {
            TempData["Success"] = "Approved. It will be done within a minute, and every owner will get an email about it.";
        }

        return RedirectToAction(nameof(Index));
    }
}
