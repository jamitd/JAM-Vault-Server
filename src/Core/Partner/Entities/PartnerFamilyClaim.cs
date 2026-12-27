using Bit.Core.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Entities;

/// <summary>
/// The only link between someone's work record and their own family vault. The portal and the business are never told
/// more than whether there is one, and it is deleted once the terms for people who have left have run out.
/// </summary>
public class PartnerFamilyClaim : ITableObject<Guid>
{
    /// <summary>How long someone keeps a free vault, or gets on top of what they paid for, once the offer ends.</summary>
    public const int FreeDaysAfterOffer = 60;

    public Guid Id { get; set; }
    public Guid PartnerMemberId { get; set; }

    /// <summary>
    /// The family vault. Until <see cref="ClaimedDate"/> it is only set aside, and its owner has not set it up yet.
    /// </summary>
    public Guid? OrganizationId { get; set; }

    /// <summary>What the link in the last invitation has to match. Null once the vault has been claimed.</summary>
    public Guid? InvitationCode { get; set; }
    public DateTime? InvitationDate { get; set; }

    /// <summary>How many invitations were sent on the day of the last one.</summary>
    public int InvitationsSent { get; set; }

    /// <summary>How many emails the last invitation has sent to a personal address.</summary>
    public int PersonalEmailsSent { get; set; }
    public DateTime? ClaimedDate { get; set; }

    /// <summary>The offer whose terms the family vault has, or None for the terms for people who have left.</summary>
    public PartnerFamilyOffer Offer { get; set; }

    /// <summary>The end of the time that the person has paid for, without any free time.</summary>
    public DateTime? PaidUntil { get; set; }

    /// <summary>When the offer ended. Null while it applies.</summary>
    public DateTime? EndedDate { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
