using System.Security.Cryptography;
using System.Text.Json;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Enums;
using Bit.Core.Models.Data.Organizations.OrganizationUsers;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;

namespace Bit.Core.Partner.Commands;

/// <param name="WorkEmail">In lower case.</param>
/// <param name="SharedVaultIds">Null leaves the person's shared vaults as they are.</param>
/// <param name="LeavingEmails">Whether a student is told in advance. Null leaves this as it is.</param>
public record SavePartnerMemberRequest(
    string BusinessExternalId,
    string ExternalId,
    long Revision,
    PartnerMemberType Type,
    string Name,
    string WorkEmail,
    bool WorkVault,
    OrganizationUserType Role,
    IReadOnlyList<Guid>? SharedVaultIds,
    PartnerMemberStatus Status,
    DateTime? LeavesAt,
    bool StartAgain,
    bool? LeavingEmails);

public interface ISavePartnerMemberCommand
{
    /// <summary>
    /// Makes the person match the request, except for the changes that an owner has to approve first. The revision is
    /// recorded last, so a request that was interrupted can be sent again and carries on from where it stopped.
    /// </summary>
    Task<CommandResult<PartnerMemberDetails>> SaveAsync(SavePartnerMemberRequest request);
}

public class SavePartnerMemberCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository,
    IPartnerContextQuery partnerContextQuery,
    IApplyPartnerMemberCommand applyPartnerMemberCommand,
    PartnerBusinessLock partnerBusinessLock,
    TimeProvider timeProvider) : ISavePartnerMemberCommand
{
    public const int BulkLimit = 5;
    private const int _bulkMinimumForShare = 3;
    private const int _bulkShare = 4;

    public async Task<CommandResult<PartnerMemberDetails>> SaveAsync(SavePartnerMemberRequest request)
    {
        using var _ = await partnerBusinessLock.AcquireAsync(request.BusinessExternalId);

        var business = await partnerBusinessRepository.GetByExternalIdAsync(request.BusinessExternalId);
        if (business is null || business.Revision == 0)
        {
            return new PartnerNotFound();
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var context = await partnerContextQuery.GetAsync(business);
        var member = context.Members.FirstOrDefault(m => m.ExternalId == request.ExternalId);
        var hash = Hash(request);
        if (member is not null && request.Revision <= member.Revision)
        {
            return request.Revision == member.Revision && member.RequestHash == hash
                ? context.GetDetails(member, now)
                : new PartnerStaleRevision();
        }

        var error = Validate(context, member, request, now);
        if (error is not null)
        {
            return error;
        }

        if (member is null)
        {
            member = new PartnerMember
            {
                PartnerBusinessId = business.Id,
                ExternalId = request.ExternalId,
                Name = request.Name,
                Email = request.WorkEmail,
                Type = request.Type,
                CreationDate = now,
                RevisionDate = now,
            };
            await partnerMemberRepository.CreateAsync(member);
            context.Members.Add(member);
        }

        error = await UpdateAsync(context, member, request, now);
        if (error is not null)
        {
            return error;
        }

        member.RequestHash = hash;
        member.Revision = request.Revision;
        await SaveAsync(member, now);
        return context.GetDetails(member, now);
    }

    private static Error? Validate(
        PartnerContext context, PartnerMember? member, SavePartnerMemberRequest request, DateTime now)
    {
        var organizationUser = member is null ? null : context.GetOrganizationUser(member);
        var wantsVault = request.WorkVault && request.Status == PartnerMemberStatus.Active;
        var isDeleted = member?.LockedDate is not null && organizationUser is null;
        var isLocked = member?.LockedDate is not null && organizationUser is not null;
        var emailChanges = member is not null && !PartnerContext.IsSame(member.Email, request.WorkEmail);

        if (member is { Type: PartnerMemberType.Staff } && request.Type == PartnerMemberType.Student)
        {
            return new PartnerInvalidRequest("Staff cannot be changed to students.");
        }

        if (request.Type == PartnerMemberType.Student && (request.Role != OrganizationUserType.User ||
            FindOrganizationUser(context, member, request.WorkEmail) is { } current &&
            PartnerMember.IsPrivileged(current.Type)))
        {
            return new PartnerInvalidRequest("A student's role must be user.");
        }

        if (isLocked && emailChanges)
        {
            return new PartnerInvalidRequest("workEmail cannot change while the work vault is locked.");
        }

        if (wantsVault && !context.Business.GetEmailDomains().Any(d => PartnerBusiness.IsOnDomain(request.WorkEmail, d)))
        {
            return new PartnerInvalidRequest("workEmail must be on one of the business's emailDomains.");
        }

        if (organizationUser?.UserId is not null && emailChanges && !isDeleted &&
            !context.IsOnVerifiedDomain(request.WorkEmail))
        {
            return new PartnerInvalidRequest("The new workEmail must be on a domain that has been verified.");
        }

        // The first owner's invitation is what sets the business up, and there is nobody to approve a different one.
        if (organizationUser is not null && !context.HasOwners &&
            organizationUser.Type == OrganizationUserType.Owner && emailChanges)
        {
            return new PartnerInvalidRequest("The first owner's workEmail cannot change until they have finished setup.");
        }

        if (context.Members.Any(m => m != member && UsesEmail(context, m, request.WorkEmail)))
        {
            return new PartnerEmailInUse();
        }

        if (wantsVault && isDeleted && !request.StartAgain)
        {
            return new PartnerAlreadyDeleted();
        }

        if (wantsVault && ValidateSeats(context, member, request, now) is { } seatError)
        {
            return seatError;
        }

        if (request.SharedVaultIds is not null)
        {
            var known = member?.GetSharedVaults().Select(v => v.Id).ToHashSet() ?? [];
            var allowed = context.SharedVaults
                .Where(v => request.Type == PartnerMemberType.Staff || v.StudentsAllowed)
                .Select(v => v.CollectionId)
                .ToHashSet();
            if (request.SharedVaultIds.Any(id => !known.Contains(id) && !allowed.Contains(id)))
            {
                return new PartnerUnknownSharedVault();
            }
        }

        if (organizationUser is { Type: OrganizationUserType.Owner, Status: not OrganizationUserStatusType.Revoked } &&
            (!wantsVault || request.Role != member!.Role && request.Role != OrganizationUserType.Owner) &&
            !context.HasOtherConfirmedOwner(organizationUser.Id))
        {
            return new PartnerLastOwner();
        }

        return null;
    }

    private static Error? ValidateSeats(
        PartnerContext context, PartnerMember? member, SavePartnerMemberRequest request, DateTime now)
    {
        var alreadyCounted = member is not null && context.OccupiesSeat(member, now) && member.Type == request.Type;
        if (alreadyCounted)
        {
            return null;
        }

        if (request.Type == PartnerMemberType.Student)
        {
            var students = context.CountStudents(now);
            return students >= context.Business.StudentSeats ? new PartnerStudentSeatsExceeded(students) : null;
        }

        // Someone who was already invited by hand has a seat, and so has the first owner once they are set aside one.
        var hasSeat = context.OrganizationUsers.Values.Any(u =>
            u.Status != OrganizationUserStatusType.Revoked && PartnerContext.IsSame(u.Email, request.WorkEmail) &&
            member?.Type != PartnerMemberType.Student);
        var firstOwner = context.FirstOwnerNeedsSeat(now) &&
            !PartnerContext.IsSame(context.Business.FirstOwnerEmail, request.WorkEmail);
        var staff = context.CountStaff(now) + (firstOwner ? 1 : 0);
        return !hasSeat && staff >= context.Business.Seats ? new PartnerSeatsExceeded(staff) : null;
    }

    private async Task<Error?> UpdateAsync(
        PartnerContext context, PartnerMember member, SavePartnerMemberRequest request, DateTime now)
    {
        // A newer request replaces one that is waiting.
        member.ClearPending();
        member.Name = request.Name;
        member.Type = request.Type;
        if (request.LeavingEmails is { } leavingEmails)
        {
            member.LeavingEmailsOff = !leavingEmails;
        }

        if (request.StartAgain && member.LockedDate is not null && context.GetOrganizationUser(member) is null)
        {
            member.LockedDate = null;
            member.OrganizationUserId = null;
            member.SharedVaults = "[]";
        }

        var wantsVault = request.WorkVault && request.Status == PartnerMemberStatus.Active;
        if (wantsVault && context.GetOrganizationUser(member) is null)
        {
            // Nobody has been invited yet, so the role only takes effect with the invitation, which waits for approval.
            if (request.Role != member.Role || !PartnerContext.IsSame(member.Email, request.WorkEmail))
            {
                member.Role = request.Role;
                member.RoleApproved = false;
            }

            member.Email = request.WorkEmail;
        }

        UpdateStatus(context, member, request, now);
        await SaveAsync(member, now);

        var error = await applyPartnerMemberCommand.ApplyAsync(context, member);
        if (error is not null)
        {
            return error;
        }

        if (wantsVault && context.GetOrganizationUser(member) is { } organizationUser)
        {
            await UpdateRoleAsync(context, member, organizationUser, request.Role, now);
        }

        if (!PartnerContext.IsSame(member.Email, request.WorkEmail))
        {
            if (request.Status == PartnerMemberStatus.Active && member.LockedDate is null)
            {
                await UpdateEmailAsync(context, member, request.WorkEmail, now);
            }
        }
        else
        {
            member.ClearNewEmail();
        }

        if (request.SharedVaultIds is not null && request.Status == PartnerMemberStatus.Active)
        {
            await applyPartnerMemberCommand.SetSharedVaultsAsync(context, member, [.. request.SharedVaultIds.Distinct()]);
        }

        // An invitation that was cancelled because the address changed goes out again to the new one.
        return await applyPartnerMemberCommand.ApplyAsync(context, member);
    }

    private static void UpdateStatus(
        PartnerContext context, PartnerMember member, SavePartnerMemberRequest request, DateTime now)
    {
        // Someone with a leaving date is still here until it comes, so an earlier date is a removal too.
        var leavesSooner = member.Status == PartnerMemberStatus.Left && !member.HasLeft(now) &&
            !(request.LeavesAt >= member.LeavesAt);
        var leaves = request.Status == PartnerMemberStatus.Left &&
            (member.Status == PartnerMemberStatus.Active || leavesSooner);
        var turnsOff = !leaves && member.WorkVault && !request.WorkVault &&
            (request.Status == PartnerMemberStatus.Active || !member.HasLeft(now));
        var isNew = member.Revision == 0;

        if (!isNew && (leaves || turnsOff))
        {
            if (GetRemovalReason(context, member, now) is { } reason)
            {
                member.SetPending(
                    leaves ? PartnerPendingChange.Left : PartnerPendingChange.WorkVaultOff, reason, now);
                member.PendingLeavesAt = leaves ? request.LeavesAt : null;
                return;
            }

            member.RemovalDate = now;
        }

        member.WorkVault = request.WorkVault;
        member.Status = request.Status;
        member.LeavesAt = request.Status == PartnerMemberStatus.Left ? request.LeavesAt : null;
    }

    private static PartnerPendingReason? GetRemovalReason(PartnerContext context, PartnerMember member, DateTime now)
    {
        if (context.GetOrganizationUser(member) is
            { Type: OrganizationUserType.Owner, Status: not OrganizationUserStatusType.Revoked })
        {
            return PartnerPendingReason.OwnerRemoval;
        }

        // Before setup is finished there is nobody to ask, and nobody but the first owner has a work vault to lose.
        if (!context.HasOwners)
        {
            return null;
        }

        var others = context.Members.Where(m => m != member && m.Type == member.Type).ToList();
        var removed = 1 + others.Count(m => m.RemovalDate > now.AddDays(-1));
        var total = removed + others.Count(m => !(m.RemovalDate > now.AddDays(-1)) && m.ShouldHaveVault(now));
        return removed > BulkLimit || (removed >= _bulkMinimumForShare && removed * _bulkShare > total)
            ? PartnerPendingReason.BulkLimit
            : null;
    }

    private async Task UpdateRoleAsync(PartnerContext context, PartnerMember member,
        OrganizationUserUserDetails organizationUser, OrganizationUserType role, DateTime now)
    {
        // The business can change roles by hand, so only a role that the portal itself has changed is acted on.
        if (role == member.Role || member.PendingChange is not null)
        {
            return;
        }

        if (ApplyPartnerMemberCommand.IsHigher(role, organizationUser.Type))
        {
            member.SetPending(PartnerPendingChange.Role, PartnerPendingReason.AdminOrOwner, now);
            member.PendingRole = role;
        }
        else if (organizationUser.Type == OrganizationUserType.Owner && role != OrganizationUserType.Owner)
        {
            member.SetPending(PartnerPendingChange.Role, PartnerPendingReason.OwnerRemoval, now);
            member.PendingRole = role;
        }
        else
        {
            await applyPartnerMemberCommand.SetRoleAsync(context, member, role);
        }
    }

    private async Task UpdateEmailAsync(PartnerContext context, PartnerMember member, string email, DateTime now)
    {
        var organizationUser = context.GetOrganizationUser(member);
        var waits = organizationUser is not null && context.HasOwners &&
            (PartnerMember.IsPrivileged(organizationUser.Type) || member.PendingRole is not null);
        if (!waits)
        {
            await applyPartnerMemberCommand.ChangeEmailAsync(context, member, email);
            return;
        }

        if (member.PendingChange is null)
        {
            member.SetPending(PartnerPendingChange.Email, PartnerPendingReason.AdminOrOwner, now);
        }

        member.PendingEmail = email;
    }

    private async Task SaveAsync(PartnerMember member, DateTime now)
    {
        member.RevisionDate = now;
        await partnerMemberRepository.ReplaceAsync(member);
    }

    private static OrganizationUserUserDetails? FindOrganizationUser(
        PartnerContext context, PartnerMember? member, string email) =>
        (member is null ? null : context.GetOrganizationUser(member)) ??
        context.OrganizationUsers.Values.FirstOrDefault(u => PartnerContext.IsSame(u.Email, email));

    private static bool UsesEmail(PartnerContext context, PartnerMember member, string email) =>
        (member.Status == PartnerMemberStatus.Active || context.GetOrganizationUser(member) is not null) &&
        (PartnerContext.IsSame(member.Email, email) || PartnerContext.IsSame(member.NewEmail, email) ||
            PartnerContext.IsSame(member.PendingEmail, email) ||
            PartnerContext.IsSame(context.GetOrganizationUser(member)?.Email, email));

    private static string Hash(SavePartnerMemberRequest request) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
}
