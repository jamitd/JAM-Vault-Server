using System.ComponentModel.DataAnnotations;
using Bit.Admin.Auth.TwoStep;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Bit.Admin.Auth.Models;

public class TwoStepCodeModel
{
    [Required(ErrorMessage = "Enter the code.")]
    [StringLength(64)]
    public string Code { get; set; } = string.Empty;
}

public class TwoStepSetUpModel : TwoStepCodeModel
{
    [Required]
    public string Ticket { get; set; } = string.Empty;

    [ValidateNever]
    public TwoStepSetUp SetUp { get; set; } = null!;
}

public record RecoveryCodeModel(string RecoveryCode, string ContinueUrl);
