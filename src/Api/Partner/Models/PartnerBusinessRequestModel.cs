using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Enums;
using Bit.Core.Utilities;

namespace Bit.Api.Partner.Models;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public partial class PartnerBusinessRequestModel : IValidatableObject
{
    private const int _maxDomains = 50;
    private const int _maxStoredNameLength = 50;

    [Required, Range(1, long.MaxValue)]
    public long? Revision { get; set; }

    [Required]
    public string? Name { get; set; }

    [Required, JsonConverter(typeof(PartnerEnumConverter<PartnerBusinessStatus>))]
    public PartnerBusinessStatus? Status { get; set; }

    [Required, Range(0, 100_000)]
    public int? Seats { get; set; }

    [Range(0, 500_000)]
    public int StudentSeats { get; set; }

    [Required, JsonConverter(typeof(PartnerEnumConverter<PartnerFamilyOffer>))]
    public PartnerFamilyOffer? FamilyOffer { get; set; }

    [Required, MaxLength(_maxDomains)]
    public List<string>? EmailDomains { get; set; }

    public PartnerFirstOwnerRequestModel? FirstOwner { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Organization names are stored HTML-encoded, which can make them longer.
        if (WebUtility.HtmlEncode(Name?.Trim())?.Length > _maxStoredNameLength)
        {
            yield return new ValidationResult("The name is too long.", [nameof(Name)]);
        }

        if (EmailDomains?.Any(d => d is null || !DomainRegex().IsMatch(d.Trim()) || PublicEmailDomains.Contains(d)) == true)
        {
            yield return new ValidationResult("A domain is not valid.", [nameof(EmailDomains)]);
        }
    }

    public SavePartnerBusinessRequest ToRequest(string businessId) => new(
        businessId,
        Revision!.Value,
        Name!.Trim(),
        Status!.Value,
        Seats!.Value,
        StudentSeats,
        FamilyOffer!.Value,
        EmailDomains!,
        FirstOwner?.ToFirstOwner());

    [GeneratedRegex(@"\A(?=.{4,253}\z)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z][a-z0-9-]{0,61}[a-z0-9]\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DomainRegex();
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class PartnerFirstOwnerRequestModel
{
    [Required, RegularExpression(PartnerId.Pattern)]
    public string? StaffId { get; set; }

    [Required, StringLength(200)]
    public string? Name { get; set; }

    [Required, StrictEmailAddress, StringLength(256)]
    public string? WorkEmail { get; set; }

    public PartnerFirstOwner ToFirstOwner() => new(StaffId!, WorkEmail!.Trim().ToLowerInvariant());
}
