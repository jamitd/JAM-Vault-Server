using System.Text.Json.Serialization;
using Bit.Core.Partner.Entities;
using Bit.Core.Tokens;

namespace Bit.Core.Partner.Models;

/// <summary>
/// Lets someone use the family offer. The link in the email to their work address proves that they work there. The
/// link in the email to their personal address also names their existing family vault, and proves that it is theirs.
/// </summary>
public class PartnerFamilyTokenable : ExpiringTokenable
{
    public const string ClearTextPrefix = "";
    public const string DataProtectorPurpose = "PartnerFamilyDataProtector";
    public const string TokenIdentifier = "PartnerFamily";
    public const int DaysToClaim = 14;

    public string Identifier { get; set; } = TokenIdentifier;
    public Guid ClaimId { get; set; }
    public Guid InvitationCode { get; set; }

    /// <summary>The family vault to use the offer for. Null in the link that goes to the work address.</summary>
    public Guid? FamilyId { get; set; }
    public Guid? OwnerId { get; set; }

    [JsonConstructor]
    public PartnerFamilyTokenable()
    {
    }

    public PartnerFamilyTokenable(PartnerFamilyClaim claim)
    {
        ClaimId = claim.Id;
        InvitationCode = claim.InvitationCode!.Value;
        ExpirationDate = claim.InvitationDate!.Value.AddDays(DaysToClaim);
    }

    protected override bool TokenIsValid() => Identifier == TokenIdentifier && ClaimId != default;
}
