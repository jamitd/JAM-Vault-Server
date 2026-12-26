using System.ComponentModel.DataAnnotations;
using Bit.Core.Entities;
using Bit.Core.Utilities;

namespace Bit.Core.Auth.Entities;

/// <summary>
/// The authenticator app of someone who signs in to the admin site. Admins are not vault users.
/// </summary>
public class AdminTwoStep : ITableObject<Guid>
{
    public Guid Id { get; set; }

    [MaxLength(256)]
    public string Email { get; set; } = null!;

    /// <summary>The app's key, encrypted with the server's data protection keys.</summary>
    public string ProtectedSecret { get; set; } = null!;

    /// <summary>A SHA-256 hash. The code is random and long, so it needs no slow hash.</summary>
    [MaxLength(64)]
    public string RecoveryCodeHash { get; set; } = null!;

    /// <summary>The time step of the last code that was accepted, so that no code works twice.</summary>
    public long LastUsedStep { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }
}
