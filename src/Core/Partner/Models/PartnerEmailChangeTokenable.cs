using System.Text.Json.Serialization;
using Bit.Core.Partner.Entities;
using Bit.Core.Tokens;

namespace Bit.Core.Partner.Models;

/// <summary>
/// Proves that someone can read the current work address, before the account moves to a new one.
/// </summary>
public class PartnerEmailChangeTokenable : ExpiringTokenable
{
    public const string ClearTextPrefix = "";
    public const string DataProtectorPurpose = "PartnerEmailChangeDataProtector";
    public const string TokenIdentifier = "PartnerEmailChange";
    public const int DaysToAnswer = 7;

    public string Identifier { get; set; } = TokenIdentifier;
    public Guid MemberId { get; set; }
    public string CurrentEmail { get; set; } = string.Empty;
    public string NewEmail { get; set; } = string.Empty;

    [JsonConstructor]
    public PartnerEmailChangeTokenable()
    {
    }

    public PartnerEmailChangeTokenable(PartnerMember member, DateTime now)
    {
        MemberId = member.Id;
        CurrentEmail = member.Email;
        NewEmail = member.NewEmail!;
        ExpirationDate = now.AddDays(DaysToAnswer);
    }

    /// <summary>Whether this is for the change that is still being waited for.</summary>
    public bool Matches(PartnerMember member) =>
        MemberId == member.Id && CurrentEmail == member.Email && NewEmail == member.NewEmail;

    protected override bool TokenIsValid() => Identifier == TokenIdentifier && MemberId != default;
}
