using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Auth.Enums;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Commands;

/// <param name="Id">See <see cref="PartnerRequest.Id"/>.</param>
/// <param name="Version">See <see cref="PartnerRequest.Version"/>.</param>
public record PartnerRequestAnswer(string Id, string Version);

/// <param name="Error">Null when it was done.</param>
public record PartnerRequestResult(string Id, Error? Error);

public interface IAnswerPartnerRequestsCommand
{
    /// <summary>Does what the portal asked for. It needs a new two-step code, even from someone who is signed in.</summary>
    Task<CommandResult<IReadOnlyList<PartnerRequestResult>>> ApproveAsync(Guid organizationId, User user,
        IReadOnlyList<PartnerRequestAnswer> answers, TwoFactorProviderType provider, string code);

    /// <summary>Drops the requests. Nothing changes for the people they were about.</summary>
    Task<CommandResult<IReadOnlyList<PartnerRequestResult>>> RefuseAsync(
        Guid organizationId, User user, IReadOnlyList<PartnerRequestAnswer> answers);
}

public class AnswerPartnerRequestsCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IPartnerContextQuery partnerContextQuery,
    IPartnerApprovalCode partnerApprovalCode,
    IApplyPartnerBusinessCommand applyPartnerBusinessCommand,
    IApplyPartnerMemberCommand applyPartnerMemberCommand,
    IPartnerMailService partnerMailService,
    PartnerBusinessLock partnerBusinessLock,
    TimeProvider timeProvider) : IAnswerPartnerRequestsCommand
{
    public Task<CommandResult<IReadOnlyList<PartnerRequestResult>>> ApproveAsync(Guid organizationId, User user,
        IReadOnlyList<PartnerRequestAnswer> answers, TwoFactorProviderType provider, string code) =>
        AnswerAsync(organizationId, user, answers, async context =>
        {
            // One user's codes are checked one at a time, whichever business they are for.
            using var _ = await partnerBusinessLock.AcquireAsync($"user:{user.Id}");
            return await partnerApprovalCode.CheckAsync(user, provider, code);
        }, async (context, requests) =>
        {
            var approved = new List<string>();
            var results = new List<PartnerRequestResult>();
            foreach (var request in requests)
            {
                IReadOnlyList<string> description = request.Member is null
                    ? PartnerRequestText.Describe(context.Business)
                    : PartnerRequestText.Describe(context, request.Member);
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
                    context.GetOwnerEmails(), context.Business, user.Email, approved);
            }

            return results;
        });

    public Task<CommandResult<IReadOnlyList<PartnerRequestResult>>> RefuseAsync(
        Guid organizationId, User user, IReadOnlyList<PartnerRequestAnswer> answers) =>
        AnswerAsync(organizationId, user, answers, _ => Task.FromResult<Error?>(null), async (context, requests) =>
        {
            foreach (var request in requests)
            {
                if (request.Member is null)
                {
                    context.Business.ClearPending();
                    await SaveAsync(context.Business);
                }
                else
                {
                    request.Member.DropPending();
                    await SaveAsync(request.Member);
                }
            }

            return [.. requests.Select(r => new PartnerRequestResult(r.Id, null))];
        });

    private async Task<CommandResult<IReadOnlyList<PartnerRequestResult>>> AnswerAsync(
        Guid organizationId, User user, IReadOnlyList<PartnerRequestAnswer> answers,
        Func<PartnerContext, Task<Error?>> checkAsync,
        Func<PartnerContext, IReadOnlyList<PartnerRequest>, Task<IReadOnlyList<PartnerRequestResult>>> answerAsync)
    {
        var business = await partnerBusinessRepository.GetByOrganizationIdAsync(organizationId);
        if (business is null)
        {
            return new PartnerNotFound();
        }

        using var _ = await partnerBusinessLock.AcquireAsync(business.ExternalId);
        var context = await partnerContextQuery.GetAsync(
            (await partnerBusinessRepository.GetByExternalIdAsync(business.ExternalId))!);
        if (!context.IsOwner(user.Id))
        {
            return new PartnerNotFound();
        }

        var error = await checkAsync(context);
        if (error is not null)
        {
            return error;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var waiting = PartnerRequest.GetAll(context, user).ToDictionary(r => r.Id);
        var accepted = new List<PartnerRequest>();
        var results = new List<PartnerRequestResult>();
        foreach (var answer in answers.DistinctBy(a => a.Id))
        {
            var request = waiting.GetValueOrDefault(answer.Id);
            var expires = request?.Member is null
                ? context.Business.PendingExpirationDate
                : request.Member.PendingExpirationDate;
            if (request is null || request.Version != answer.Version || expires <= now)
            {
                results.Add(new PartnerRequestResult(answer.Id, new PartnerRequestChanged()));
            }
            else if (request.IsAboutViewer)
            {
                results.Add(new PartnerRequestResult(answer.Id, new PartnerRequestAboutYou()));
            }
            else
            {
                accepted.Add(request);
            }
        }

        results.AddRange(await answerAsync(context, accepted));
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
