using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Commands;

public interface IApprovePartnerRequestsCommand
{
    /// <summary>
    /// Carries out requests that have been approved, and tells the owners. The caller holds the business's lock, and
    /// has checked that whoever approved them may do so and saw their present version.
    /// </summary>
    /// <param name="approvedBy">Who approved them, as the owners will read it.</param>
    Task<IReadOnlyList<PartnerRequestResult>> ApproveAsync(
        PartnerContext context, IReadOnlyList<PartnerRequest> requests, string approvedBy);
}

public class ApprovePartnerRequestsCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IApplyPartnerBusinessCommand applyPartnerBusinessCommand,
    IApplyPartnerMemberCommand applyPartnerMemberCommand,
    IPartnerMailService partnerMailService,
    TimeProvider timeProvider) : IApprovePartnerRequestsCommand
{
    public async Task<IReadOnlyList<PartnerRequestResult>> ApproveAsync(
        PartnerContext context, IReadOnlyList<PartnerRequest> requests, string approvedBy)
    {
        var approved = new List<string>();
        var results = new List<PartnerRequestResult>();
        foreach (var request in requests)
        {
            var description = PartnerRequestText.Describe(context, request);
            var error = request.Member is null
                ? await ApproveBusinessAsync(context)
                : await ApproveMemberAsync(context, request.Member);
            results.Add(new PartnerRequestResult(request.Id, error));
            if (error is null)
            {
                approved.AddRange(description);
            }
        }

        if (approved.Count > 0)
        {
            await partnerMailService.SendApprovedAsync(
                context.GetOwnerEmails(), context.Business, approvedBy, approved);
        }

        return results;
    }

    private async Task<Error?> ApproveBusinessAsync(PartnerContext context)
    {
        var business = context.Business;
        var domains = business.GetPendingDomains();
        foreach (var domain in domains)
        {
            var claimedBy = await organizationDomainRepository.GetClaimedDomainsByDomainNameAsync(domain);
            if (claimedBy.Any(d => d.OrganizationId != business.OrganizationId))
            {
                return new PartnerDomainInUse();
            }
        }

        if (business.PendingClose)
        {
            business.SetStatus(PartnerBusinessStatus.Closed, timeProvider.GetUtcNow().UtcDateTime);
        }

        business.SetEmailDomains([.. business.GetEmailDomains(), .. domains]);
        business.ClearPending();
        await applyPartnerBusinessCommand.ApplyAsync(business);
        await SaveAsync(business);
        return null;
    }

    private async Task<Error?> ApproveMemberAsync(PartnerContext context, PartnerMember member)
    {
        var organizationUser = context.GetOrganizationUser(member);
        var change = member.PendingChange;
        var role = member.PendingRole;
        var email = member.PendingEmail;
        var leavesAt = member.PendingLeavesAt;

        var losesOwner = change is PartnerPendingChange.Left or PartnerPendingChange.WorkVaultOff ||
            role is not null and not OrganizationUserType.Owner;
        if (losesOwner &&
            organizationUser is { Type: OrganizationUserType.Owner, Status: not OrganizationUserStatusType.Revoked } &&
            !context.HasOtherConfirmedOwner(organizationUser.Id))
        {
            return new PartnerLastOwner();
        }

        member.ClearPending();
        switch (change)
        {
            case PartnerPendingChange.Left:
                member.Status = PartnerMemberStatus.Left;
                member.LeavesAt = leavesAt;
                break;
            case PartnerPendingChange.WorkVaultOff:
                member.WorkVault = false;
                break;
            case PartnerPendingChange.Join:
                member.Role = role ?? member.Role;
                member.RoleApproved = true;
                break;
            default:
                if (role is { } newRole)
                {
                    await applyPartnerMemberCommand.SetRoleAsync(context, member, newRole);
                    member.RoleApproved = PartnerMember.IsPrivileged(newRole);
                }

                if (email is not null)
                {
                    await applyPartnerMemberCommand.ChangeEmailAsync(context, member, email);
                }

                break;
        }

        // The answer is saved first, so that the background job finishes the work if something fails here.
        await SaveAsync(member);
        var error = await applyPartnerMemberCommand.ApplyAsync(context, member);
        await SaveAsync(member);
        return error;
    }

    private Task SaveAsync(PartnerBusiness business)
    {
        business.RevisionDate = timeProvider.GetUtcNow().UtcDateTime;
        return partnerBusinessRepository.ReplaceAsync(business);
    }

    private Task SaveAsync(PartnerMember member)
    {
        member.RevisionDate = timeProvider.GetUtcNow().UtcDateTime;
        return partnerMemberRepository.ReplaceAsync(member);
    }
}
