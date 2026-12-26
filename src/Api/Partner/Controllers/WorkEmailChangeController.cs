using System.ComponentModel.DataAnnotations;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Exceptions;
using Bit.Core.Partner.Commands;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Api.Partner.Controllers;

/// <summary>
/// Behind the link that asks someone to agree to a new work email. The link proves that they can read the current
/// address, so they do not have to be signed in. Opening it changes nothing, because email scanners open links too.
/// </summary>
[Route("work-email-change")]
[AllowAnonymous]
public class WorkEmailChangeController(IChangePartnerWorkEmailCommand changePartnerWorkEmailCommand) : Controller
{
    [HttpPost("details")]
    public async Task<PartnerEmailChange> GetDetailsAsync([FromBody] WorkEmailChangeModel model) =>
        ToResponse(await changePartnerWorkEmailCommand.GetAsync(model.Token));

    [HttpPost("agree")]
    public async Task<PartnerEmailChange> AgreeAsync([FromBody] WorkEmailChangeModel model) =>
        ToResponse(await changePartnerWorkEmailCommand.AgreeAsync(model.Token));

    [HttpPost("refuse")]
    public async Task<PartnerEmailChange> RefuseAsync([FromBody] WorkEmailChangeModel model) =>
        ToResponse(await changePartnerWorkEmailCommand.RefuseAsync(model.Token));

    private static PartnerEmailChange ToResponse(CommandResult<PartnerEmailChange> result) =>
        result.Match(error => throw new BadRequestException(error.Message), change => change);
}

public class WorkEmailChangeModel
{
    [Required]
    [StringLength(5000)]
    public required string Token { get; set; }
}
