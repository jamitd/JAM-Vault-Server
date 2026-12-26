using System.Globalization;
using Bit.Api.AdminConsole.Models.Request.Organizations;
using Bit.Api.Vault.Models.Request;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Queries;
using Bit.Core.Context;
using Bit.Core.Exceptions;
using Bit.Core.Vault.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Bit.Api.Billing.Attributes;

/// <summary>
/// Refuses requests that would add or change items while the account plan is view-only. Reads always pass, and so do
/// anonymous actions and those marked with <see cref="AllowWhenViewOnlyAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class RequiresWritableVaultAttribute : Attribute, IAsyncActionFilter
{
    public const string ErrorMessage =
        "This account can view and export items, but cannot add or change them until its plan is renewed.";

    /// <summary>
    /// True when the ids in the request are cipher ids, which may belong to a view-only organization.
    /// </summary>
    public bool ResolveCiphers { get; init; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var method = context.HttpContext.Request.Method;
        var metadata = context.ActionDescriptor.EndpointMetadata;
        var isExempt = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) ||
            metadata.OfType<AllowWhenViewOnlyAttribute>().Any() || metadata.OfType<IAllowAnonymous>().Any();

        if (!isExempt && await IsViewOnlyAsync(context))
        {
            throw new BadRequestException(ErrorMessage);
        }

        await next();
    }

    private async Task<bool> IsViewOnlyAsync(ActionExecutingContext context)
    {
        var services = context.HttpContext.RequestServices;
        var currentContext = services.GetRequiredService<ICurrentContext>();
        var query = services.GetRequiredService<IVaultWriteAccessQuery>();

        // An organization's own API key has no user.
        var routeOrganizationId = currentContext.UserId.HasValue
            ? GetRouteOrganizationId(context)
            : currentContext.OrganizationId;
        if (routeOrganizationId.HasValue)
        {
            return await query.IsOrganizationViewOnlyAsync(routeOrganizationId.Value);
        }

        if (currentContext.UserId is not { } userId)
        {
            return false;
        }

        var access = await query.GetByUserIdAsync(userId);
        if (access.PersonalVaultIsViewOnly)
        {
            return true;
        }

        var organizationIds = GetModelOrganizationIds(context).ToHashSet();
        if (ResolveCiphers && access.ViewOnlyOrganizationIds.Count > 0)
        {
            organizationIds.UnionWith(await GetCipherOrganizationIdsAsync(
                context, userId, access, services.GetRequiredService<ICipherRepository>()));
        }

        if (organizationIds.Overlaps(access.ViewOnlyOrganizationIds))
        {
            return true;
        }

        // Someone joining an organization is not a member of it yet.
        foreach (var organizationId in organizationIds.Except(access.WritableOrganizationIds))
        {
            if (await query.IsOrganizationViewOnlyAsync(organizationId))
            {
                return true;
            }
        }

        return false;
    }

    private static Guid? GetRouteOrganizationId(ActionExecutingContext context)
    {
        if (context.ActionArguments.Values.OfType<Organization>().FirstOrDefault() is { } organization)
        {
            return organization.Id;
        }

        foreach (var name in new[] { "orgId", "organizationId" })
        {
            var value = context.ActionArguments.TryGetValue(name, out var argument)
                ? argument
                : context.RouteData.Values.GetValueOrDefault(name);
            if (ParseId(value) is { } id)
            {
                return id;
            }
        }

        return null;
    }

    private static IEnumerable<Guid> GetModelOrganizationIds(ActionExecutingContext context) =>
        context.ActionArguments.Values.SelectMany(GetOrganizationIds).Select(ParseId).OfType<Guid>();

    private static IEnumerable<object?> GetOrganizationIds(object? model) => model switch
    {
        CipherRequestModel m => [m.OrganizationId],
        CipherCreateRequestModel m => [m.Cipher?.OrganizationId],
        CipherShareRequestModel m => [m.Cipher?.OrganizationId],
        CipherBulkShareRequestModel m => m.Ciphers?.Select(c => c.OrganizationId) ?? [],
        CipherBulkDeleteRequestModel m => [m.OrganizationId],
        CipherBulkRestoreRequestModel m => [m.OrganizationId],
        CipherBulkUpdateCollectionsRequestModel m => [m.OrganizationId],
        CipherBulkUpdateSharedFoldersRequestModel m => [m.OrganizationId],
        AcceptOrganizationInviteLinkRequestModel m => [m.OrganizationId],
        ConfirmOrganizationInviteLinkRequestModel m => [m.OrganizationId],
        _ => [],
    };

    private static async Task<IEnumerable<Guid>> GetCipherOrganizationIdsAsync(ActionExecutingContext context,
        Guid userId, VaultWriteAccess access, ICipherRepository cipherRepository)
    {
        if (ParseId(context.RouteData.Values.GetValueOrDefault("id")) is { } cipherId)
        {
            var cipher = await cipherRepository.GetByIdAsync(cipherId);
            return cipher?.OrganizationId is { } organizationId ? [organizationId] : [];
        }

        var cipherIds = context.ActionArguments.Values.SelectMany(GetCipherIds).Select(ParseId).OfType<Guid>()
            .ToHashSet();
        if (cipherIds.Count == 0)
        {
            return [];
        }

        // The admin forms of the bulk requests name their organization, so the user's own list covers the rest.
        var ciphers = await cipherRepository.GetManyByUserIdAsync(userId);
        return ciphers
            .Where(c => cipherIds.Contains(c.Id) && c.OrganizationId.HasValue)
            .Select(c => c.OrganizationId!.Value);
    }

    private static IEnumerable<object?> GetCipherIds(object? model) => model switch
    {
        CipherBulkArchiveRequestModel m => m.Ids?.Cast<object?>() ?? [],
        CipherBulkUnarchiveRequestModel m => m.Ids?.Cast<object?>() ?? [],
        CipherBulkDeleteRequestModel m => m.Ids ?? [],
        CipherBulkRestoreRequestModel m => m.Ids ?? [],
        CipherBulkMoveRequestModel m => m.Ids ?? [],
        CipherBulkShareRequestModel m => m.Ciphers?.Select(c => (object?)c.Id) ?? [],
        _ => [],
    };

    private static Guid? ParseId(object? value) => value switch
    {
        Guid id => id == Guid.Empty ? null : id,
        null => null,
        _ => Guid.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var id) && id != Guid.Empty
            ? id
            : null,
    };
}
