using Bit.Core.AdminConsole.Entities;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Models.Data.Organizations.OrganizationUsers;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;

namespace Bit.Core.Partner.Models;

/// <summary>
/// A business with its people and their memberships, loaded together so that rules can compare them.
/// </summary>
public class PartnerContext
{
    public required PartnerBusiness Business { get; init; }

    /// <summary>Null while the business has never had seats.</summary>
    public required Organization? Organization { get; init; }
    public required List<PartnerMember> Members { get; init; }
    public required Dictionary<Guid, OrganizationUserUserDetails> OrganizationUsers { get; init; }
    public required ICollection<OrganizationDomain> Domains { get; init; }
    public required ICollection<PartnerSharedVault> SharedVaults { get; init; }

    /// <summary>By the ID of the member.</summary>
    public required Dictionary<Guid, PartnerFamilyClaim> FamilyClaims { get; init; }

    /// <summary>Whether an owner has turned on account recovery with automatic enrolment, which students need.</summary>
    public required bool ReadyForStudents { get; init; }

    /// <summary>
    /// Whether the first owner has finished setup, so that there is someone to approve requests. This stays true if the
    /// organization is disabled, because that must not let requests through without approval.
    /// </summary>
    public bool HasOwners => Organization is { Status: OrganizationStatusType.Created };

    /// <summary>Whether people can be invited.</summary>
    public bool IsSetUp => HasOwners && Organization!.Enabled && Business.Status != PartnerBusinessStatus.Closed;

    public IReadOnlyList<string> GetOwnerEmails() =>
        [.. OrganizationUsers.Values
            .Where(u => u is { Type: OrganizationUserType.Owner, Status: OrganizationUserStatusType.Confirmed })
            .Select(u => u.Email)];

    public OrganizationUserUserDetails? GetOrganizationUser(PartnerMember member) =>
        member.OrganizationUserId is { } id ? OrganizationUsers.GetValueOrDefault(id) : null;

    /// <summary>
    /// The person's role in JAM Vault, whoever gave it to them. Null when they have not been invited.
    /// </summary>
    public OrganizationUserType? GetRole(PartnerMember member) => GetOrganizationUser(member)?.Type;

    public bool IsOnVerifiedDomain(string email) =>
        Domains.Any(d => d.VerifiedDate.HasValue && PartnerBusiness.IsOnDomain(email, d.DomainName));

    public bool IsOwner(Guid userId) => HasOwners && OrganizationUsers.Values.Any(u =>
        u.UserId == userId && u is
        { Type: OrganizationUserType.Owner, Status: OrganizationUserStatusType.Confirmed });

    public bool HasOtherConfirmedOwner(Guid organizationUserId) => OrganizationUsers.Values.Any(u =>
        u.Id != organizationUserId && u is
        { Type: OrganizationUserType.Owner, Status: OrganizationUserStatusType.Confirmed });

    public bool OccupiesSeat(PartnerMember member, DateTime now) => GetOrganizationUser(member) is { } organizationUser
        ? organizationUser.Status != OrganizationUserStatusType.Revoked
        : member.IsWaitingForInvitation(now);

    public int CountStudents(DateTime now) =>
        Members.Count(m => m.Type == PartnerMemberType.Student && OccupiesSeat(m, now));

    /// <summary>
    /// Everyone who is not a student counts as staff, including people whom the business invited by hand.
    /// </summary>
    public int CountStaff(DateTime now)
    {
        var students = Members.Where(m => m.Type == PartnerMemberType.Student)
            .Select(m => m.OrganizationUserId).OfType<Guid>().ToHashSet();
        var joined = OrganizationUsers.Values
            .Count(u => u.Status != OrganizationUserStatusType.Revoked && !students.Contains(u.Id));
        var waiting = Members.Where(m => m.Type == PartnerMemberType.Staff && m.IsWaitingForInvitation(now)).ToList();
        return joined + waiting.Count(m => !IsInvitedByHand(m));
    }

    /// <summary>Whether the first owner still has to be invited and is not among the people the portal has sent.</summary>
    public bool FirstOwnerNeedsSeat(DateTime now) => Business.FirstOwnerEmail is { } email &&
        !Members.Any(m => m.IsWaitingForInvitation(now) && IsSame(m.Email, email));

    public PartnerMemberVaultState GetVaultState(PartnerMember member, DateTime now)
    {
        var organizationUser = GetOrganizationUser(member);
        if (organizationUser is null)
        {
            if (member.LockedDate is not null)
            {
                return PartnerMemberVaultState.Deleted;
            }

            if (!member.IsWaitingForInvitation(now))
            {
                return PartnerMemberVaultState.None;
            }

            return IsOnVerifiedDomain(member.Email)
                ? PartnerMemberVaultState.WaitingForApproval
                : PartnerMemberVaultState.WaitingForDomain;
        }

        return organizationUser.Status switch
        {
            OrganizationUserStatusType.Invited => PartnerMemberVaultState.Invited,
            OrganizationUserStatusType.Accepted => PartnerMemberVaultState.WaitingForAdmin,
            OrganizationUserStatusType.Confirmed => PartnerMemberVaultState.Ready,
            _ => PartnerMemberVaultState.Locked,
        };
    }

    /// <summary>The family offer that the person has now. A suspended business's staff keep theirs.</summary>
    public PartnerFamilyOffer GetFamilyOffer(PartnerMember member, DateTime now) =>
        member.Type == PartnerMemberType.Staff && !member.HasLeft(now) &&
        Business.Status != PartnerBusinessStatus.Closed
            ? Business.FamilyOffer
            : PartnerFamilyOffer.None;

    /// <summary>All that the portal may know. After the offer ends, that is not even whether there is a vault.</summary>
    public PartnerFamilyVaultState GetFamilyVaultState(PartnerMember member, DateTime now)
    {
        if (GetFamilyOffer(member, now) == PartnerFamilyOffer.None)
        {
            return PartnerFamilyVaultState.NotEligible;
        }

        return FamilyClaims.GetValueOrDefault(member.Id)?.ClaimedDate is null
            ? PartnerFamilyVaultState.NotClaimed
            : PartnerFamilyVaultState.Claimed;
    }

    public PartnerMemberDetails GetDetails(PartnerMember member, DateTime now) =>
        new(member, GetRole(member), GetVaultState(member, now), GetFamilyVaultState(member, now));

    public static bool IsSame(string? email, string? other) =>
        string.Equals(email, other, StringComparison.OrdinalIgnoreCase);

    private bool IsInvitedByHand(PartnerMember member) =>
        OrganizationUsers.Values.Any(u => u.Status != OrganizationUserStatusType.Revoked && IsSame(u.Email, member.Email));
}

/// <param name="Role">Null when the person has not been invited.</param>
public record PartnerMemberDetails(
    PartnerMember Member,
    OrganizationUserType? Role,
    PartnerMemberVaultState VaultState,
    PartnerFamilyVaultState FamilyVaultState);
