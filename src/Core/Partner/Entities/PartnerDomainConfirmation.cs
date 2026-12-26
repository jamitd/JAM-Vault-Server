using System.ComponentModel.DataAnnotations;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Entities;

/// <summary>
/// A record of who at JAM vouched for a business's domain. It is only ever added to.
/// </summary>
public class PartnerDomainConfirmation : ITableObject<Guid>
{
    public Guid Id { get; set; }
    public Guid PartnerBusinessId { get; set; }

    [MaxLength(255)]
    public string DomainName { get; set; } = null!;

    /// <summary>The email address that signed in to the admin page.</summary>
    [MaxLength(256)]
    public string ConfirmedBy { get; set; } = null!;
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
