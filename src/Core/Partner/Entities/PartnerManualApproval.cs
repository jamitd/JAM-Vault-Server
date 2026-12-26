using System.ComponentModel.DataAnnotations;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Entities;

/// <summary>
/// A member of JAM staff approving what the customer portal asked for, because no owner of the business could. The
/// admin page only adds it. The API's background job carries it out and then fills in the outcome.
/// </summary>
public class PartnerManualApproval : ITableObject<Guid>
{
    public Guid Id { get; set; }
    public Guid PartnerBusinessId { get; set; }

    /// <summary>See <see cref="Models.PartnerRequest.Id"/>.</summary>
    [MaxLength(64)]
    public string RequestId { get; set; } = null!;

    /// <summary>See <see cref="Models.PartnerRequest.Version"/>.</summary>
    [MaxLength(64)]
    public string RequestVersion { get; set; } = null!;

    /// <summary>What the member of JAM staff saw and approved.</summary>
    [MaxLength(2000)]
    public string Description { get; set; } = null!;

    /// <summary>How JAM checked with the business.</summary>
    [MaxLength(500)]
    public string Reason { get; set; } = null!;

    /// <summary>The email address that signed in to the admin page.</summary>
    [MaxLength(256)]
    public string ApprovedBy { get; set; } = null!;

    /// <summary>Null until the background job has dealt with it.</summary>
    public DateTime? ProcessedDate { get; set; }

    /// <summary>Why it could not be carried out. Null when it was.</summary>
    [MaxLength(500)]
    public string? Problem { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
