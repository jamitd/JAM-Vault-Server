using System.ComponentModel.DataAnnotations;
using Bit.Core.Utilities;

namespace Bit.Core.Platform.AdminActivity;

/// <summary>
/// One thing that someone did on the admin site. Entries are never changed or deleted.
/// </summary>
public class AdminActivity
{
    public Guid Id { get; set; } = CoreHelpers.GenerateComb();

    /// <summary>The admin, who works for JAM. Customers are recorded by ID only.</summary>
    [MaxLength(256)]
    public string AdminEmail { get; set; } = null!;
    public AdminActivityType Type { get; set; }
    public AdminActivityTargetType TargetType { get; set; }
    public Guid? TargetId { get; set; }

    /// <summary>What changed, without anybody's name or email address.</summary>
    [MaxLength(200)]
    public string? Detail { get; set; }
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
}

public enum AdminActivityTargetType : byte
{
    None = 0,
    Organization = 1,
    User = 2,
    Invitation = 3,
}

public enum AdminActivityType : byte
{
    SignedIn = 0,
    TwoStepSetUp = 1,
    RecoveryCodeUsed = 2,
    TwoStepLocked = 3,

    CustomerInvited = 10,
    InvitationResent = 11,
    InvitationCancelled = 12,
    PlanChanged = 13,
    DiscountSet = 14,
    DiscountRemoved = 15,
    FreeTimeAdded = 16,
    PlanSuspended = 17,
    PlanResumed = 18,
    MovedToFamily = 19,
    MovedToIndividual = 20,
    DomainConfirmed = 21,
    PortalRequestApproved = 22,

    AccountChanged = 30,
    AccountDeleted = 31,

    ServerUpdateCheckRequested = 40,
    ServerUpdateRequested = 41,
}
