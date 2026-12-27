using Bit.Core.AdminConsole.Models.Data;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.Interfaces;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.InviteUsers;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.InviteUsers.Models;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.RestoreUser.v1;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.RevokeUser.v2;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.Auth.UserFeatures.WorkAccountLock;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Exceptions;
using Bit.Core.Models.Data;
using Bit.Core.Models.Data.Organizations.OrganizationUsers;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;
using Bit.Core.Services;

namespace Bit.Core.Partner.Commands;

public interface IApplyPartnerMemberCommand
{
    /// <summary>
    /// Makes the person's work vault match their record: invites, locks or unlocks them. It can be repeated safely,
    /// and it does nothing when they already match. It changes the record, which the caller must save.
    /// </summary>
    /// <returns>Null when it worked, or the reason why it could not be done.</returns>
    Task<Error?> ApplyAsync(PartnerContext context, PartnerMember member);

    /// <summary>
    /// Makes the shared vaults that the portal gave the person match the list. Access given by hand is left alone.
    /// </summary>
    Task SetSharedVaultsAsync(PartnerContext context, PartnerMember member, IReadOnlyCollection<Guid> ids);

    /// <summary>Changes the role of someone who has been invited.</summary>
    Task SetRoleAsync(PartnerContext context, PartnerMember member, OrganizationUserType role);

    /// <summary>
    /// Asks the person to agree to a new work email or, if they have not accepted their invitation, moves the
    /// invitation to the new address.
    /// </summary>
    Task ChangeEmailAsync(PartnerContext context, PartnerMember member, string email);
}

public class ApplyPartnerMemberCommand(
    IOrganizationUserRepository organizationUserRepository,
    ISendOrganizationInvitesCommand sendOrganizationInvitesCommand,
    IRemoveOrganizationUserCommand removeOrganizationUserCommand,
    IRevokeOrganizationUserCommand revokeOrganizationUserCommand,
    IRestoreOrganizationUserCommand restoreOrganizationUserCommand,
    ILockWorkAccountCommand lockWorkAccountCommand,
    IUnlockWorkAccountCommand unlockWorkAccountCommand,
    IPartnerMailService partnerMailService,
    IEventService eventService,
    TimeProvider timeProvider) : IApplyPartnerMemberCommand
{
    public async Task<Error?> ApplyAsync(PartnerContext context, PartnerMember member)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await LinkExistingMemberAsync(context, member, now);
        SyncEmail(context, member);

        if (!member.ShouldHaveVault(now))
        {
            return await CloseVaultAsync(context, member, now);
        }

        if (member.LockedDate is not null)
        {
            return context.GetOrganizationUser(member) is null
                ? null
                : await ReopenVaultAsync(context, member);
        }

        if (member.OrganizationUserId is null)
        {
            await InviteIfReadyAsync(context, member, now);
        }

        return null;
    }

    /// <summary>
    /// The first owner, and anyone whom the business invited by hand, is already a member when the portal sends them.
    /// </summary>
    private async Task LinkExistingMemberAsync(PartnerContext context, PartnerMember member, DateTime now)
    {
        if (!member.IsWaitingForInvitation(now))
        {
            return;
        }

        var existing = context.OrganizationUsers.Values.FirstOrDefault(u =>
            u.Status != OrganizationUserStatusType.Revoked && PartnerContext.IsSame(u.Email, member.Email) &&
            context.Members.All(m => m.OrganizationUserId != u.Id));
        if (existing is null)
        {
            return;
        }

        member.OrganizationUserId = existing.Id;
        if (IsHigher(member.Role, existing.Type))
        {
            var role = member.Role;
            member.Role = OrganizationUserType.User;
            if (member.RoleApproved)
            {
                await SetRoleAsync(context, member, role);
            }
            else
            {
                member.SetPending(PartnerPendingChange.Role, PartnerPendingReason.AdminOrOwner, now);
                member.PendingRole = role;
            }
        }

        await SetSharedVaultsAsync(context, member, [.. member.GetSharedVaults().Select(v => v.Id)]);
    }

    /// <summary>A person can change their own work email in JAM Vault, or do it because the portal asked.</summary>
    private static void SyncEmail(PartnerContext context, PartnerMember member)
    {
        var current = context.GetOrganizationUser(member)?.Email;
        if (string.IsNullOrWhiteSpace(current))
        {
            return;
        }

        member.Email = current.ToLowerInvariant();
        if (PartnerContext.IsSame(member.NewEmail, current))
        {
            member.ClearNewEmail();
        }
    }

    private async Task InviteIfReadyAsync(PartnerContext context, PartnerMember member, DateTime now)
    {
        if (!context.IsSetUp || !context.IsOnVerifiedDomain(member.Email) ||
            (member.Type == PartnerMemberType.Student && !context.ReadyForStudents))
        {
            return;
        }

        if (PartnerMember.IsPrivileged(member.Role) && !member.RoleApproved)
        {
            if (member.PendingChange is null)
            {
                member.SetPending(PartnerPendingChange.Join, PartnerPendingReason.AdminOrOwner, now);
                member.PendingRole = member.Role;
            }

            return;
        }

        var organization = context.Organization!;
        if (context.OrganizationUsers.Values.Count(u => u.Status != OrganizationUserStatusType.Revoked) >=
            organization.Seats)
        {
            // Someone invited by hand has taken the seat. The person waits until there is one.
            return;
        }

        var organizationUser = OrganizationUser.CreateInvited(organization.Id, member.Email, member.Role);
        organizationUser.ExternalId = member.ExternalId;
        var shared = member.GetSharedVaults()
            .Select(v => context.SharedVaults.FirstOrDefault(s => s.CollectionId == v.Id))
            .OfType<PartnerSharedVault>()
            .Where(v => member.Type == PartnerMemberType.Staff || v.StudentsAllowed)
            .ToList();
        await organizationUserRepository.CreateAsync(organizationUser, shared.Select(v => CreateAccess(v, member)));
        member.OrganizationUserId = organizationUser.Id;
        member.SetSharedVaults(shared.Select(v => new PartnerMemberSharedVault(v.CollectionId, true)));
        AddToContext(context, organizationUser);

        await eventService.LogOrganizationUserEventAsync(
            organizationUser, EventType.OrganizationUser_Invited, EventSystemUser.PublicApi);
        await sendOrganizationInvitesCommand.SendInvitesAsync(
            new SendInvitesRequest([organizationUser], organization, initOrganization: false));
    }

    private async Task<Error?> CloseVaultAsync(PartnerContext context, PartnerMember member, DateTime now)
    {
        member.ClearNewEmail();
        if (context.GetOrganizationUser(member) is not { } organizationUser)
        {
            if (member.LockedDate is null)
            {
                member.OrganizationUserId = null;
                member.Role = OrganizationUserType.User;
                member.RoleApproved = false;
            }

            return null;
        }

        if (member.LockedDate is not null)
        {
            return null;
        }

        if (organizationUser.Type == OrganizationUserType.Owner && !context.HasOtherConfirmedOwner(organizationUser.Id))
        {
            return new PartnerLastOwner();
        }

        if (organizationUser.UserId is not { } userId)
        {
            await CancelInvitationAsync(context, member, organizationUser);
            member.Role = OrganizationUserType.User;
            member.RoleApproved = false;
            return null;
        }

        var result = await lockWorkAccountCommand.LockAsync(organizationUser.OrganizationId, userId);
        if (result.IsError)
        {
            if (result.AsError is not (AccountNotClaimed or LockedByAnotherOrganization))
            {
                throw new InvalidOperationException($"Locking a work account failed: {result.AsError.GetType().Name}.");
            }

            // The account is not the business's to lock, for example because the person moved it to an address
            // elsewhere. Their access to the business still has to end.
            await RevokeAsync(organizationUser);
            if (result.AsError is AccountNotClaimed && context.IsOnVerifiedDomain(organizationUser.Email))
            {
                // This one is the business's, so reporting it as locked would hide an account that still works.
                throw new InvalidOperationException("A work account on a trusted domain could not be locked.");
            }
        }

        member.LockedDate = now;
        organizationUser.Status = OrganizationUserStatusType.Revoked;

        // If the person comes back, being an admin or owner again needs a new approval.
        await SetRoleAsync(context, member, OrganizationUserType.User);
        member.RoleApproved = false;
        return null;
    }

    private async Task<Error?> ReopenVaultAsync(PartnerContext context, PartnerMember member)
    {
        var details = context.GetOrganizationUser(member)!;
        if (details.UserId is { } userId)
        {
            var result = await unlockWorkAccountCommand.UnlockAsync(details.OrganizationId, userId);
            if (result.IsError)
            {
                return new PartnerCannotReopen();
            }
        }

        // An account that was not the business's to lock was only revoked.
        var organizationUser = await organizationUserRepository.GetByIdAsync(details.Id);
        if (organizationUser is { Status: OrganizationUserStatusType.Revoked })
        {
            try
            {
                await restoreOrganizationUserCommand.RestoreUserAsync(organizationUser, EventSystemUser.PublicApi);
            }
            catch (BadRequestException)
            {
                return new PartnerCannotReopen();
            }
        }

        details.Status = (await organizationUserRepository.GetByIdAsync(details.Id))!.Status;
        member.LockedDate = null;
        return null;
    }

    public async Task SetSharedVaultsAsync(PartnerContext context, PartnerMember member, IReadOnlyCollection<Guid> ids)
    {
        var previous = member.GetSharedVaults().ToDictionary(v => v.Id);
        if (context.GetOrganizationUser(member) is not { } details)
        {
            member.SetSharedVaults(ids.Select(id => new PartnerMemberSharedVault(id, false)));
            return;
        }

        var (organizationUser, access) = await organizationUserRepository.GetByIdWithCollectionsAsync(details.Id);
        var shown = context.SharedVaults.ToDictionary(v => v.CollectionId);
        var wanted = access.ToDictionary(a => a.Id);
        var result = new List<PartnerMemberSharedVault>();

        foreach (var id in ids)
        {
            var alreadyGiven = previous.GetValueOrDefault(id)?.Given == true;
            if (!shown.TryGetValue(id, out var sharedVault))
            {
                // It has been hidden from the portal, which can no longer change who is in it.
                result.Add(new PartnerMemberSharedVault(id, alreadyGiven));
            }
            else if (!wanted.TryGetValue(id, out var current))
            {
                wanted[id] = CreateAccess(sharedVault, member);
                result.Add(new PartnerMemberSharedVault(id, true));
            }
            else
            {
                // Students may only view. Any other access that is already there stays as it is.
                if (member.Type == PartnerMemberType.Student && !current.ReadOnly)
                {
                    wanted[id] = CreateAccess(sharedVault, member);
                }

                result.Add(new PartnerMemberSharedVault(id, alreadyGiven));
            }
        }

        foreach (var (id, _) in previous.Where(p => p.Value.Given && !ids.Contains(p.Key) && shown.ContainsKey(p.Key)))
        {
            wanted.Remove(id);
        }

        await organizationUserRepository.ReplaceAsync(organizationUser!, [.. wanted.Values]);
        member.SetSharedVaults(result);
    }

    public async Task SetRoleAsync(PartnerContext context, PartnerMember member, OrganizationUserType role)
    {
        member.Role = role;
        if (context.GetOrganizationUser(member) is not { } details || details.Type == role)
        {
            return;
        }

        var organizationUser = await organizationUserRepository.GetByIdAsync(details.Id);
        organizationUser!.Type = role;
        organizationUser.Permissions = null;
        organizationUser.RevisionDate = timeProvider.GetUtcNow().UtcDateTime;
        await organizationUserRepository.ReplaceAsync(organizationUser);
        await eventService.LogOrganizationUserEventAsync(
            organizationUser, EventType.OrganizationUser_Updated, EventSystemUser.PublicApi);
        details.Type = role;
    }

    public async Task ChangeEmailAsync(PartnerContext context, PartnerMember member, string email)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (context.GetOrganizationUser(member) is not { } organizationUser)
        {
            member.Email = email;
            return;
        }

        if (organizationUser.UserId is null)
        {
            var previous = member.Email;
            await CancelInvitationAsync(context, member, organizationUser);
            member.Email = email;
            await partnerMailService.SendInvitationMovedAsync(previous, context.Business.Name);
            return;
        }

        if (PartnerContext.IsSame(member.NewEmail, email))
        {
            return;
        }

        member.NewEmail = email;
        member.NewEmailRequestedDate = now;
        member.NewEmailConfirmedDate = null;
        await partnerMailService.SendConfirmNewEmailAsync(member, context.Business.Name);
    }

    private async Task CancelInvitationAsync(
        PartnerContext context, PartnerMember member, OrganizationUserUserDetails organizationUser)
    {
        await removeOrganizationUserCommand.RemoveUserAsync(
            organizationUser.OrganizationId, organizationUser.Id, EventSystemUser.PublicApi);
        context.OrganizationUsers.Remove(organizationUser.Id);
        member.OrganizationUserId = null;
        member.SetSharedVaults(member.GetSharedVaults().Select(v => v with { Given = false }));
    }

    private async Task RevokeAsync(OrganizationUserUserDetails organizationUser)
    {
        if (organizationUser.Status == OrganizationUserStatusType.Revoked)
        {
            return;
        }

        var results = await revokeOrganizationUserCommand.RevokeUsersAsync(new RevokeOrganizationUsersRequest(
            organizationUser.OrganizationId, [organizationUser.Id], new SystemUser(EventSystemUser.PublicApi),
            RevocationReason.Manual));
        if (results.Single().Result.IsError)
        {
            throw new InvalidOperationException("Revoking a member failed.");
        }
    }

    private static void AddToContext(PartnerContext context, OrganizationUser organizationUser) =>
        context.OrganizationUsers[organizationUser.Id] = new OrganizationUserUserDetails
        {
            Id = organizationUser.Id,
            OrganizationId = organizationUser.OrganizationId,
            Email = organizationUser.Email,
            Status = organizationUser.Status,
            Type = organizationUser.Type,
        };

    private static CollectionAccessSelection CreateAccess(PartnerSharedVault sharedVault, PartnerMember member) => new()
    {
        Id = sharedVault.CollectionId,
        ReadOnly = member.Type == PartnerMemberType.Student || !sharedVault.CanEdit,
    };

    /// <summary>Whether the first role can do more than the second. A custom role counts as an ordinary user.</summary>
    public static bool IsHigher(OrganizationUserType role, OrganizationUserType other) => Rank(role) > Rank(other);

    private static int Rank(OrganizationUserType role) => role switch
    {
        OrganizationUserType.Owner => 2,
        OrganizationUserType.Admin => 1,
        _ => 0,
    };
}
