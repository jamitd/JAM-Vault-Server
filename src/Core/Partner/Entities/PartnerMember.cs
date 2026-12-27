using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Enums;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Entities;

/// <summary>
/// A member of staff or a student as the customer portal last described them, without any change that still waits
/// for an owner's approval.
/// </summary>
public class PartnerMember : ITableObject<Guid>
{
    private static readonly int[] _leavingEmailDays = [30, 7];

    public Guid Id { get; set; }
    public Guid PartnerBusinessId { get; set; }

    /// <summary>The portal's own permanent ID. It is case-sensitive.</summary>
    [MaxLength(64)]
    public string ExternalId { get; set; } = null!;

    /// <summary>The last revision that was applied in full, or 0 when none has been.</summary>
    public long Revision { get; set; }

    /// <summary>A hash of the last request, to tell a repeat from a different request with the same revision.</summary>
    [MaxLength(64)]
    public string RequestHash { get; set; } = string.Empty;
    public PartnerMemberType Type { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>The work email in force, which is the one the person signs in with once they have joined.</summary>
    [MaxLength(256)]
    public string Email { get; set; } = null!;
    public bool WorkVault { get; set; }

    /// <summary>
    /// The role that the portal asked for. An owner or admin of the business may have given a different one by hand.
    /// </summary>
    public OrganizationUserType Role { get; set; } = OrganizationUserType.User;

    /// <summary>Whether an owner has agreed to invite this person as an admin or owner.</summary>
    public bool RoleApproved { get; set; }
    public PartnerMemberStatus Status { get; set; }
    public DateTime? LeavesAt { get; set; }

    /// <summary>A JSON array of <see cref="PartnerMemberSharedVault"/>.</summary>
    public string SharedVaults { get; set; } = "[]";

    /// <summary>The membership this person was invited with. Null until they have been invited.</summary>
    public Guid? OrganizationUserId { get; set; }

    /// <summary>The email address the person has been asked to change to, until they have done it.</summary>
    [MaxLength(256)]
    public string? NewEmail { get; set; }
    public DateTime? NewEmailRequestedDate { get; set; }

    /// <summary>When the person agreed to the change from their current address.</summary>
    public DateTime? NewEmailConfirmedDate { get; set; }

    /// <summary>When the work vault was locked. Null while it is in use.</summary>
    public DateTime? LockedDate { get; set; }

    /// <summary>
    /// When the portal last removed this person without an owner's approval. Counts towards the bulk limit.
    /// </summary>
    public DateTime? RemovalDate { get; set; }
    public PartnerPendingChange? PendingChange { get; set; }
    public PartnerPendingReason? PendingReason { get; set; }
    public OrganizationUserType? PendingRole { get; set; }

    [MaxLength(256)]
    public string? PendingEmail { get; set; }
    public DateTime? PendingLeavesAt { get; set; }
    public DateTime? PendingRequestedDate { get; set; }
    public DateTime? PendingExpirationDate { get; set; }

    /// <summary>Whether the business's owners have been emailed about the waiting request.</summary>
    public bool PendingNotified { get; set; }

    /// <summary>A hash of the last state that the portal was sent an event about.</summary>
    [MaxLength(64)]
    public string NotifiedState { get; set; } = string.Empty;
    public DateTime CreationDate { get; set; } = DateTime.UtcNow;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;

    /// <summary>Whether the school has asked for a student not to be told in advance that they are leaving.</summary>
    public bool LeavingEmailsOff { get; set; }

    /// <summary>The last email about leaving that was sent, as the number of days it was due before.</summary>
    public int? LeavingEmailDays { get; set; }

    /// <summary>The leaving date that the email gave.</summary>
    public DateTime? LeavingEmailLeavesAt { get; set; }

    public void SetNewId()
    {
        Id = CoreHelpers.GenerateComb();
    }

    /// <summary>Whether the person should have a work vault that they can use.</summary>
    public bool ShouldHaveVault(DateTime now) => WorkVault && !HasLeft(now);

    public bool HasLeft(DateTime now) => Status == PartnerMemberStatus.Left && (LeavesAt is null || LeavesAt <= now);

    /// <returns>The email that a student should get now about leaving, or null when none is due.</returns>
    public int? GetLeavingEmailDue(DateTime now)
    {
        if (Type != PartnerMemberType.Student || Status != PartnerMemberStatus.Left || LeavingEmailsOff ||
            LockedDate is not null || !(LeavesAt > now))
        {
            return null;
        }

        var due = _leavingEmailDays.Where(days => LeavesAt <= now.AddDays(days)).ToList();
        var sent = LeavingEmailLeavesAt == LeavesAt ? LeavingEmailDays : null;
        return due.Count > 0 && due.Min() < (sent ?? int.MaxValue) ? due.Min() : null;
    }

    /// <summary>Whether the person takes up a seat although they have not been invited yet.</summary>
    public bool IsWaitingForInvitation(DateTime now) =>
        ShouldHaveVault(now) && OrganizationUserId is null && LockedDate is null;

    public static bool IsPrivileged(OrganizationUserType role) =>
        role is OrganizationUserType.Admin or OrganizationUserType.Owner;

    public IReadOnlyList<PartnerMemberSharedVault> GetSharedVaults() =>
        JsonSerializer.Deserialize<List<PartnerMemberSharedVault>>(SharedVaults) ?? [];

    public void SetSharedVaults(IEnumerable<PartnerMemberSharedVault> sharedVaults) =>
        SharedVaults = JsonSerializer.Serialize(sharedVaults);

    public void SetPending(PartnerPendingChange change, PartnerPendingReason reason, DateTime now)
    {
        PendingChange = change;
        PendingReason = reason;
        PendingRole = null;
        PendingEmail = null;
        PendingLeavesAt = null;
        PendingRequestedDate = now;
        PendingExpirationDate = now.AddDays(PartnerApproval.DaysToAnswer);
        PendingNotified = false;
    }

    /// <summary>
    /// Drops a request that was refused or that nobody answered, so that the person's record says what is in force.
    /// </summary>
    public void DropPending()
    {
        if (PendingChange == PartnerPendingChange.Join)
        {
            WorkVault = false;
            Role = OrganizationUserType.User;
        }

        ClearPending();
    }

    public void ClearNewEmail()
    {
        NewEmail = null;
        NewEmailRequestedDate = null;
        NewEmailConfirmedDate = null;
    }

    public void ClearPending()
    {
        PendingChange = null;
        PendingReason = null;
        PendingRole = null;
        PendingEmail = null;
        PendingLeavesAt = null;
        PendingRequestedDate = null;
        PendingExpirationDate = null;
        PendingNotified = false;
    }
}

/// <param name="Given">
/// False when the person already had access by other means, so that taking the shared vault off the portal's list
/// leaves that access alone.
/// </param>
public record PartnerMemberSharedVault(Guid Id, bool Given);

public static class PartnerApproval
{
    public const int DaysToAnswer = 7;
}
