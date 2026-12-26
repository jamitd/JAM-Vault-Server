using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Auth.Entities;

/// <summary>
/// Stops a work account from being used after its owner has left the organization that claimed it.
/// </summary>
public class AccountLock : ITableObject<Guid>
{
    public const int DaysUntilDeletion = 90;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    /// <summary>The organization that asked for the lock.</summary>
    public Guid OrganizationId { get; set; }

    /// <summary>When the account becomes due for deletion. Nothing deletes it yet.</summary>
    public DateTime DeletionDate { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
