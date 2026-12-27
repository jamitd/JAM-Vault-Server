using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.AccountDeletion.Entities;

/// <summary>
/// Remembers which warnings have been sent before an organization or a personal account is deleted. Exactly one of
/// <see cref="OrganizationId"/> and <see cref="UserId"/> is set.
/// </summary>
public class ScheduledDeletion : ITableObject<Guid>
{
    /// <summary>Nothing is deleted until this many days after the last warning went out.</summary>
    public const int LastWarningDays = 7;

    public Guid Id { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? UserId { get; set; }

    /// <summary>The date that the warnings give. It moves back if a warning goes out late, never forward.</summary>
    public DateTime DeletionDate { get; set; }

    /// <summary>The last warning that was sent, as the number of days it was due before the deletion.</summary>
    public int? WarnedDays { get; set; }
    public DateTime? WarnedDate { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }

    /// <param name="earliestDate">When the account may be deleted, if there was time for every warning.</param>
    /// <param name="warningDays">How many days before the deletion each warning is due.</param>
    /// <param name="now">The time now.</param>
    public void Start(DateTime earliestDate, IReadOnlyList<int> warningDays, DateTime now)
    {
        var firstWarning = now.AddDays(warningDays.Max());
        DeletionDate = earliestDate > firstWarning ? earliestDate : firstWarning;
        WarnedDays = null;
        WarnedDate = null;
        RevisionDate = now;
    }

    /// <returns>The warning to send now, or null when none is due.</returns>
    public int? GetWarningDue(IReadOnlyList<int> warningDays, DateTime now)
    {
        var due = warningDays.Where(days => DeletionDate <= now.AddDays(days)).ToList();
        return due.Count > 0 && due.Min() < (WarnedDays ?? int.MaxValue) ? due.Min() : null;
    }

    public void SetWarned(int days, DateTime now)
    {
        var earliestDate = now.AddDays(LastWarningDays);
        if (DeletionDate < earliestDate)
        {
            DeletionDate = earliestDate;
        }

        WarnedDays = days;
        WarnedDate = now;
        RevisionDate = now;
    }

    public bool IsDue(DateTime now) =>
        WarnedDays == LastWarningDays && WarnedDate <= now.AddDays(-LastWarningDays) && DeletionDate <= now;
}
