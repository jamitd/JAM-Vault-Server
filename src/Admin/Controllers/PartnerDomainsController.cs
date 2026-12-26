using Bit.Admin.Enums;
using Bit.Admin.Models;
using Bit.Admin.Services;
using Bit.Admin.Utilities;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Platform.AdminActivity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Admin.Controllers;

/// <summary>
/// Where JAM staff confirm that a domain belongs to a customer who was added in the customer portal.
/// </summary>
[Authorize]
[Route("portal-domains")]
public class PartnerDomainsController(
    IPartnerWaitingDomainsQuery waitingDomainsQuery,
    IConfirmPartnerDomainCommand confirmDomainCommand,
    IPartnerBusinessRepository partnerBusinessRepository,
    IAdminActivityLogger activityLogger) : Controller
{
    [HttpGet("{businessId?}")]
    [RequirePermission(Permission.Tools_ConfirmPartnerDomains)]
    public async Task<IActionResult> Index(string? businessId) =>
        View(new PartnerDomainsModel(businessId, await waitingDomainsQuery.GetAsync(businessId)));

    [HttpPost("{businessId}/{domainId:guid}/confirm")]
    [ValidateAntiForgeryToken]
    [RequirePermission(Permission.Tools_ConfirmPartnerDomains)]
    public async Task<IActionResult> Confirm(string businessId, Guid domainId)
    {
        var result = await confirmDomainCommand.ConfirmAsync(businessId, domainId, User.Identity!.Name!);
        if (result.IsError)
        {
            TempData["Error"] = result.AsError.Message;
        }
        else
        {
            var business = await partnerBusinessRepository.GetByExternalIdAsync(businessId);
            await activityLogger.LogAsync(
                AdminActivityType.DomainConfirmed, AdminActivityTargetType.Organization, business?.OrganizationId);
            TempData["Success"] = "Domain confirmed. Any waiting invitations will be sent automatically.";
        }

        return RedirectToAction(nameof(Index), new { businessId });
    }
}
