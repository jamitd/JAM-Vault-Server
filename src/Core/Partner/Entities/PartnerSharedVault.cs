using System.ComponentModel.DataAnnotations;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Entities;

/// <summary>
/// A shared vault that an owner or admin of the business has chosen to show in the customer portal.
/// </summary>
public class PartnerSharedVault : ITableObject<Guid>
{
    public Guid Id { get; set; }
    public Guid CollectionId { get; set; }

    /// <summary>
    /// A readable copy of the name, which the owner's or admin's device sent because they chose to show it.
    /// </summary>
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>Whether people whom the portal adds can change items, and not only view them.</summary>
    public bool CanEdit { get; set; }
    public bool StudentsAllowed { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
