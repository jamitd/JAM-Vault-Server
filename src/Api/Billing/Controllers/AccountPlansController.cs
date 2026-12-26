using Bit.Api.Billing.Models.Responses;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.HttpExtensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Api.Billing.Controllers;

[Route("account/plans")]
[Authorize("Application")]
public class AccountPlansController(
    IAccountPlanRepository accountPlanRepository,
    IOrganizationUserRepository organizationUserRepository,
    IUserService userService,
    TimeProvider timeProvider) : Controller
{
    /// <summary>
    /// Returns the plans that cover the signed-in user. Only the owner of a plan is told when it ends.
    /// </summary>
    [HttpGet("")]
    public async Task<ListResponseModel<AccountPlanResponseModel>> GetAsync()
    {
        var userId = userService.GetProperUserId(User) ?? throw new UnauthorizedAccessException();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var sources = await accountPlanRepository.GetManySourcesByUserIdAsync(userId);
        var ownedOrganizationIds =
            (await organizationUserRepository.GetManyByUserAsync(userId))
            .Where(ou => ou is
            {
                Type: OrganizationUserType.Owner,
                Status: OrganizationUserStatusType.Confirmed,
            })
            .Select(ou => ou.OrganizationId)
            .ToHashSet();

        var plans = sources
            .Where(source => source is { PlanId: not null, Type: not null })
            .Select(source =>
            {
                var isOwner = source.OrganizationId is null ||
                    ownedOrganizationIds.Contains(source.OrganizationId.Value);
                return new AccountPlanResponseModel
                {
                    OrganizationId = source.OrganizationId,
                    Type = source.Type!.Value,
                    State = AccountPlan.CalculateState(
                        source.Type.Value, source.ValidUntil, source.SuspendedDate, now),
                    IsOwner = isOwner,
                    ValidUntil = isOwner ? source.ValidUntil : null,
                };
            });

        return new ListResponseModel<AccountPlanResponseModel>(plans);
    }
}
