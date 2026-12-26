using Bit.Api.Auth.Models.Request;
using Bit.Api.Auth.Models.Response;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.Auth.MicrosoftSso;
using Bit.Core.Auth.Repositories;
using Bit.Core.Context;
using Bit.Core.Exceptions;
using Bit.Core.Repositories;
using Bit.Core.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Api.Auth.Controllers;

/// <summary>
/// An organization's settings for Sign in with Microsoft.
/// </summary>
[Route("organizations/{organizationId:guid}/microsoft-sso")]
[Authorize("Application")]
public class MicrosoftSsoController(
    ICurrentContext currentContext,
    IOrganizationRepository organizationRepository,
    ISsoConfigRepository ssoConfigRepository,
    IUpdateMicrosoftSsoCommand updateMicrosoftSsoCommand,
    GlobalSettings globalSettings) : Controller
{
    [HttpGet]
    public async Task<MicrosoftSsoResponseModel> Get(Guid organizationId)
    {
        if (!await currentContext.ManageSso(organizationId))
        {
            throw new NotFoundException();
        }

        return await GetResponseAsync(await GetOrganizationAsync(organizationId));
    }

    /// <summary>
    /// Saves the settings. Only owners can, because whoever runs the chosen Microsoft tenant can sign in as members.
    /// </summary>
    [HttpPut]
    public async Task<MicrosoftSsoResponseModel> Put(Guid organizationId, [FromBody] MicrosoftSsoRequestModel model)
    {
        if (!await currentContext.OrganizationOwner(organizationId))
        {
            throw new NotFoundException();
        }

        var organization = await GetOrganizationAsync(organizationId);
        await updateMicrosoftSsoCommand.UpdateAsync(organization, model.Enabled, model.TenantId);
        return await GetResponseAsync(organization);
    }

    private async Task<Organization> GetOrganizationAsync(Guid organizationId) =>
        await organizationRepository.GetByIdAsync(organizationId) ?? throw new NotFoundException();

    private async Task<MicrosoftSsoResponseModel> GetResponseAsync(Organization organization) =>
        new(organization, await ssoConfigRepository.GetByOrganizationIdAsync(organization.Id), globalSettings);
}
