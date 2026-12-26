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
/// The businesses that JAM's customer portal sets up and bills.
/// </summary>
[Route("partner/v1/businesses")]
[Authorize(Policies.Partner)]
[PartnerApi]
public class PartnerBusinessesController(
    ISavePartnerBusinessCommand savePartnerBusinessCommand,
    IPartnerBusinessDetailsQuery partnerBusinessDetailsQuery,
    ILogger<PartnerBusinessesController> logger) : Controller
{
    [HttpGet("{businessId}")]
    [ProducesResponseType<PartnerBusinessResponseModel>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAsync(string businessId)
    {
        var details = PartnerId.IsValid(businessId) ? await partnerBusinessDetailsQuery.GetAsync(businessId) : null;
        return details is null
            ? PartnerApiAttribute.CreateResult(HttpContext, new PartnerNotFound())
            : Ok(new PartnerBusinessResponseModel(details));
    }

    [HttpPut("{businessId}")]
    [ProducesResponseType<PartnerBusinessResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<PartnerBusinessResponseModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<PartnerBusinessResponseModel>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> PutAsync(string businessId, [FromBody] PartnerBusinessRequestModel model)
    {
        if (!PartnerId.IsValid(businessId))
        {
            return PartnerApiAttribute.CreateResult(HttpContext, new PartnerInvalidRequest("The business ID is not valid."));
        }

        var result = await savePartnerBusinessCommand.SaveAsync(model.ToRequest(businessId));
        logger.LogInformation(
            "Partner request {RequestId} saved business {BusinessId} at revision {Revision}: {Result}",
            PartnerApiAttribute.GetRequestId(HttpContext), businessId, model.Revision,
            result.Match(error => (error as PartnerError)?.Code ?? error.GetType().Name, _ => "ok"));

        return result.Match(
            error => PartnerApiAttribute.CreateResult(HttpContext, error),
            saved => StatusCode(
                saved switch
                {
                    { Created: true } => StatusCodes.Status201Created,
                    _ when saved.Details.Business.HasPending() => StatusCodes.Status202Accepted,
                    _ => StatusCodes.Status200OK,
                },
                new PartnerBusinessResponseModel(saved.Details)));
    }
}
