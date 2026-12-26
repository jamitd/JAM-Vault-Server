using System.ComponentModel.DataAnnotations;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Entities;

/// <summary>
/// An event that is waiting to be sent to the customer portal. It is deleted once it has been delivered.
/// </summary>
public class PartnerEvent : ITableObject<Guid>
{
    public Guid Id { get; set; }

    /// <summary>The portal's ID for the business.</summary>
    [MaxLength(64)]
    public string BusinessExternalId { get; set; } = null!;

    /// <summary>The portal's ID for the person, or null when the event is about the business.</summary>
    [MaxLength(64)]
    public string? MemberExternalId { get; set; }
    public int Attempts { get; set; }
    public DateTime NextAttemptDate { get; set; } = DateTime.UtcNow;
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
