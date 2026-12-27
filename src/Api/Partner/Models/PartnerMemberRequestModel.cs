using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Bit.Core.Enums;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Enums;
using Bit.Core.Utilities;

namespace Bit.Api.Partner.Models;

public enum PartnerMemberRole
{
    User,
    Admin,
    Owner,
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class PartnerMemberRequestModel : IValidatableObject
{
    private const int _maxSharedVaults = 100;

    [Required, Range(1, long.MaxValue)]
    public long? Revision { get; set; }

    [JsonConverter(typeof(PartnerEnumConverter<PartnerMemberType>))]
    public PartnerMemberType Type { get; set; }

    [Required, StringLength(200)]
    public string? Name { get; set; }

    [Required, StrictEmailAddress, StringLength(256)]
    public string? WorkEmail { get; set; }

    [Required]
    public bool? WorkVault { get; set; }

    [JsonConverter(typeof(PartnerEnumConverter<PartnerMemberRole>))]
    public PartnerMemberRole? Role { get; set; }

    [MaxLength(_maxSharedVaults)]
    public List<Guid>? SharedVaultIds { get; set; }

    [Required, JsonConverter(typeof(PartnerEnumConverter<PartnerMemberStatus>))]
    public PartnerMemberStatus? Status { get; set; }

    public DateTimeOffset? LeavesAt { get; set; }

    public bool? StartAgain { get; set; }

    public bool? LeavingEmails { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (WorkVault == true && Role is null)
        {
            yield return new ValidationResult("role is needed when workVault is true.", [nameof(Role)]);
        }

        if (Status == PartnerMemberStatus.Left && LeavesAt is null)
        {
            yield return new ValidationResult("leavesAt is needed when status is left.", [nameof(LeavesAt)]);
        }

        if (Status == PartnerMemberStatus.Active && LeavesAt is not null)
        {
            yield return new ValidationResult("leavesAt is only for status left.", [nameof(LeavesAt)]);
        }

        if (StartAgain == false)
        {
            yield return new ValidationResult("startAgain can only be true.", [nameof(StartAgain)]);
        }

        if (LeavingEmails is not null && Type != PartnerMemberType.Student)
        {
            yield return new ValidationResult("leavingEmails is only for students.", [nameof(LeavingEmails)]);
        }
    }

    public SavePartnerMemberRequest ToRequest(string businessId, string staffId) => new(
        businessId,
        staffId,
        Revision!.Value,
        Type,
        Name!.Trim(),
        WorkEmail!.Trim().ToLowerInvariant(),
        WorkVault!.Value,
        Role switch
        {
            PartnerMemberRole.Owner => OrganizationUserType.Owner,
            PartnerMemberRole.Admin => OrganizationUserType.Admin,
            _ => OrganizationUserType.User,
        },
        SharedVaultIds,
        Status!.Value,
        LeavesAt?.UtcDateTime,
        StartAgain == true,
        LeavingEmails);
}
