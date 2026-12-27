using Bit.Api.Partner.Models;
using Bit.Api.Partner.Utilities;
using Bit.Core.Auth.Identity;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Api.Partner.Controllers;

/// <summary>
/// The staff and students of the businesses that JAM's customer portal looks after.
/// </summary>
[Route("partner/v1/businesses/{businessId}")]
[Authorize(Policies.Partner)]
[PartnerApi]
public class PartnerStaffController(
    ISavePartnerMemberCommand savePartnerMemberCommand,
    IPartnerMemberQuery partnerMemberQuery,
    IInvitePartnerFamilyCommand invitePartnerFamilyCommand,
    ILogger<PartnerStaffController> logger) : Controller
{
    [HttpGet("staff")]
    [ProducesResponseType<PartnerMemberPageResponseModel>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPageAsync(string businessId, [FromQuery] string? cursor)
    {
        if (cursor is not null && !PartnerId.IsValid(cursor))
        {
            return PartnerApiAttribute.CreateResult(HttpContext, new PartnerInvalidRequest("The cursor is not valid."));
        }

        var page = PartnerId.IsValid(businessId) ? await partnerMemberQuery.GetPageAsync(businessId, cursor) : null;
        return page is null ? NotFoundResult() : Ok(new PartnerMemberPageResponseModel(page));
    }

    [HttpGet("staff/{staffId}")]
    [ProducesResponseType<PartnerMemberResponseModel>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAsync(string businessId, string staffId)
    {
        var details = PartnerId.IsValid(businessId) && PartnerId.IsValid(staffId)
            ? await partnerMemberQuery.GetAsync(businessId, staffId)
            : null;
        return details is null ? NotFoundResult() : Ok(new PartnerMemberResponseModel(details));
    }

    [HttpPut("staff/{staffId}")]
    [ProducesResponseType<PartnerMemberResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<PartnerMemberResponseModel>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> PutAsync(
        string businessId, string staffId, [FromBody] PartnerMemberRequestModel model)
    {
        if (!PartnerId.IsValid(businessId))
        {
            return NotFoundResult();
        }

        if (!PartnerId.IsValid(staffId))
        {
            return PartnerApiAttribute.CreateResult(HttpContext, new PartnerInvalidRequest("The staff ID is not valid."));
        }

        var result = await savePartnerMemberCommand.SaveAsync(model.ToRequest(businessId, staffId));
        logger.LogInformation(
            "Partner request {RequestId} saved staff {StaffId} of business {BusinessId} at revision {Revision}: {Result}",
            PartnerApiAttribute.GetRequestId(HttpContext), staffId, businessId, model.Revision,
            result.Match(error => (error as PartnerError)?.Code ?? error.GetType().Name, _ => "ok"));

        return result.Match(
            error => PartnerApiAttribute.CreateResult(HttpContext, error),
            details => StatusCode(
                details.Member.PendingChange is null ? StatusCodes.Status200OK : StatusCodes.Status202Accepted,
                new PartnerMemberResponseModel(details)));
    }

    [HttpPost("staff/{staffId}/family-invitation")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> InviteFamilyAsync(string businessId, string staffId)
    {
        if (!PartnerId.IsValid(businessId) || !PartnerId.IsValid(staffId))
        {
            return NotFoundResult();
        }

        var result = await invitePartnerFamilyCommand.InviteAsync(businessId, staffId);
        return result.Match<IActionResult>(
            error => PartnerApiAttribute.CreateResult(HttpContext, error), _ => Accepted());
    }

    [HttpGet("shared-vaults")]
    [ProducesResponseType<PartnerSharedVaultsResponseModel>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSharedVaultsAsync(string businessId)
    {
        var sharedVaults = PartnerId.IsValid(businessId)
            ? await partnerMemberQuery.GetSharedVaultsAsync(businessId)
            : null;
        return sharedVaults is null ? NotFoundResult() : Ok(new PartnerSharedVaultsResponseModel(sharedVaults));
    }

    private IActionResult NotFoundResult() => PartnerApiAttribute.CreateResult(HttpContext, new PartnerNotFound());
}
