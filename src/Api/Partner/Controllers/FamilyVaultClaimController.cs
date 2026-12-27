using System.ComponentModel.DataAnnotations;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Exceptions;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Enums;
using Bit.Core.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Api.Partner.Controllers;

/// <summary>
/// Behind the links that let someone claim the family vault that comes with their job. The person does not need an
/// account yet, so the link itself is what lets them in.
/// </summary>
[Route("family-vault-claim")]
[AllowAnonymous]
public class FamilyVaultClaimController(IClaimPartnerFamilyCommand claimPartnerFamilyCommand) : Controller
{
    [HttpPost("details")]
    public async Task<FamilyVaultClaimResponseModel> GetDetailsAsync([FromBody] FamilyVaultClaimModel model) =>
        ToResponse(await claimPartnerFamilyCommand.GetAsync(model.Token));

    [HttpPost("start")]
    public async Task<FamilyVaultClaimResponseModel> StartAsync([FromBody] FamilyVaultClaimStartModel model) =>
        ToResponse(await claimPartnerFamilyCommand.StartAsync(model.Token, model.PersonalEmail));

    [HttpPost("use-existing")]
    public async Task<FamilyVaultClaimResponseModel> UseExistingAsync([FromBody] FamilyVaultClaimModel model) =>
        ToResponse(await claimPartnerFamilyCommand.UseExistingAsync(model.Token));

    private static FamilyVaultClaimResponseModel ToResponse(CommandResult<PartnerFamilyInvitation> result) =>
        result.Match(error => throw new BadRequestException(error.Message), invitation =>
            new FamilyVaultClaimResponseModel(
                invitation.BusinessName, invitation.Offer == PartnerFamilyOffer.Free, invitation.EmailSent));
}

public class FamilyVaultClaimModel
{
    [Required]
    [StringLength(5000)]
    public required string Token { get; set; }
}

public class FamilyVaultClaimStartModel : FamilyVaultClaimModel
{
    [Required]
    [StrictEmailAddress]
    [StringLength(256)]
    public required string PersonalEmail { get; set; }
}

/// <param name="BusinessName">The business whose offer it is.</param>
/// <param name="IsFree">False when it is half price.</param>
/// <param name="EmailSent">Whether an email has already gone to a personal address.</param>
public record FamilyVaultClaimResponseModel(string BusinessName, bool IsFree, bool EmailSent);
