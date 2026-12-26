using System.Net.Mime;
using Bit.Api.Partner.Models;
using Bit.Core.Auth.Identity;
using Bit.Core.Entities;
using Bit.Core.Exceptions;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Queries;
using Bit.Core.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Api.Partner.Controllers;

/// <summary>
/// Where the owners of a business answer what the customer portal has asked for. The portal's key cannot call this.
/// </summary>
[Route("organizations/{organizationId:guid}/portal-approvals")]
[Authorize(Policies.Application)]
public class PartnerApprovalsController(
    IUserService userService,
    IPartnerRequestsQuery partnerRequestsQuery,
    IPartnerApprovalCode partnerApprovalCode,
    IAnswerPartnerRequestsCommand answerPartnerRequestsCommand,
    ILogger<PartnerApprovalsController> logger) : Controller
{
    [HttpGet("")]
    public async Task<PartnerApprovalsResponseModel> GetAsync(Guid organizationId)
    {
        var user = await GetUserAsync();
        var requests = await partnerRequestsQuery.GetAsync(organizationId, user) ?? throw new NotFoundException();
        return new PartnerApprovalsResponseModel(requests, await partnerApprovalCode.GetProvidersAsync(user));
    }

    /// <summary>Starts an approval with a security key. The answer is what the key has to sign.</summary>
    [HttpPost("security-key-challenge")]
    public async Task<IActionResult> CreateSecurityKeyChallengeAsync(Guid organizationId)
    {
        var user = await GetUserAsync();
        if (await partnerRequestsQuery.GetAsync(organizationId, user) is null)
        {
            throw new NotFoundException();
        }

        return Content(
            await partnerApprovalCode.CreateSecurityKeyChallengeAsync(user) ?? throw new NotFoundException(),
            MediaTypeNames.Application.Json);
    }

    [HttpPost("approve")]
    public async Task<PartnerApprovalResultsResponseModel> ApproveAsync(
        Guid organizationId, [FromBody] ApprovePartnerRequestsModel model)
    {
        var user = await GetUserAsync();
        var result = await answerPartnerRequestsCommand.ApproveAsync(
            organizationId, user, model.ToAnswers(), model.TwoFactorProvider!.Value, model.TwoFactorToken);
        logger.LogInformation("User {UserId} approved portal requests of organization {OrganizationId}: {Result}",
            user.Id, organizationId, result.Match(error => error.GetType().Name, _ => "ok"));
        return ToResponse(result.Match(error => throw ToException(error), results => results));
    }

    [HttpPost("refuse")]
    public async Task<PartnerApprovalResultsResponseModel> RefuseAsync(
        Guid organizationId, [FromBody] RefusePartnerRequestsModel model)
    {
        var user = await GetUserAsync();
        var result = await answerPartnerRequestsCommand.RefuseAsync(organizationId, user, model.ToAnswers());
        logger.LogInformation("User {UserId} refused portal requests of organization {OrganizationId}: {Result}",
            user.Id, organizationId, result.Match(error => error.GetType().Name, _ => "ok"));
        return ToResponse(result.Match(error => throw ToException(error), results => results));
    }

    private async Task<User> GetUserAsync() =>
        await userService.GetUserByPrincipalAsync(User) ?? throw new UnauthorizedAccessException();

    private static PartnerApprovalResultsResponseModel ToResponse(IReadOnlyList<PartnerRequestResult> results) =>
        new(results);

    private static Exception ToException(Core.AdminConsole.Utilities.v2.Error error) =>
        error is PartnerNotFound ? new NotFoundException() : new BadRequestException(error.Message);
}
