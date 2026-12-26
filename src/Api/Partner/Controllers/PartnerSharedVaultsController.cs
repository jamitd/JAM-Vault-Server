using System.ComponentModel.DataAnnotations;
using Bit.Core.Auth.Identity;
using Bit.Core.Enums;
using Bit.Core.Exceptions;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Api.Partner.Controllers;

/// <summary>
/// Where the owners and admins of a business choose which shared vaults the customer portal can see.
/// </summary>
[Route("organizations/{organizationId:guid}/portal-shared-vaults")]
[Authorize(Policies.Application)]
public class PartnerSharedVaultsController(
    IUserService userService,
    IOrganizationUserRepository organizationUserRepository,
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerSharedVaultRepository partnerSharedVaultRepository,
    IShowPartnerSharedVaultCommand showPartnerSharedVaultCommand) : Controller
{
    [HttpGet("")]
    public async Task<IEnumerable<PartnerShownVaultModel>> GetAllAsync(Guid organizationId)
    {
        await CheckAccessAsync(organizationId);
        return (await partnerSharedVaultRepository.GetManyByOrganizationIdAsync(organizationId))
            .Select(v => new PartnerShownVaultModel(v));
    }

    [HttpPut("{collectionId:guid}")]
    public async Task<PartnerShownVaultModel> PutAsync(
        Guid organizationId, Guid collectionId, [FromBody] ShowPartnerVaultModel model)
    {
        await CheckAccessAsync(organizationId);
        var result = await showPartnerSharedVaultCommand.ShowAsync(new ShowPartnerSharedVaultRequest(
            organizationId, collectionId, model.Name.Trim(), model.CanEdit, model.StudentsAllowed));
        return result.Match(_ => throw new NotFoundException(), saved => new PartnerShownVaultModel(saved));
    }

    [HttpDelete("{collectionId:guid}")]
    public async Task DeleteAsync(Guid organizationId, Guid collectionId)
    {
        await CheckAccessAsync(organizationId);
        await showPartnerSharedVaultCommand.HideAsync(organizationId, collectionId);
    }

    private async Task CheckAccessAsync(Guid organizationId)
    {
        var user = await userService.GetUserByPrincipalAsync(User) ?? throw new UnauthorizedAccessException();
        if (await organizationUserRepository.GetByOrganizationAsync(organizationId, user.Id) is not
            {
                Status: OrganizationUserStatusType.Confirmed,
                Type: OrganizationUserType.Owner or OrganizationUserType.Admin,
            } ||
            await partnerBusinessRepository.GetByOrganizationIdAsync(organizationId) is null)
        {
            throw new NotFoundException();
        }
    }
}

public class ShowPartnerVaultModel
{
    /// <summary>The name in readable form. The person has agreed that the customer portal will see it.</summary>
    [Required]
    [StringLength(200)]
    public required string Name { get; set; }

    /// <summary>Whether people whom the portal adds can change items. Students never can.</summary>
    public bool CanEdit { get; set; }
    public bool StudentsAllowed { get; set; }
}

public class PartnerShownVaultModel(PartnerSharedVault sharedVault)
{
    public Guid CollectionId { get; } = sharedVault.CollectionId;
    public string Name { get; } = sharedVault.Name;
    public bool CanEdit { get; } = sharedVault.CanEdit;
    public bool StudentsAllowed { get; } = sharedVault.StudentsAllowed;
}
