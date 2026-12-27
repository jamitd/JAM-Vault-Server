using System.Security.Cryptography;
using System.Text.Json;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bit.Core.Partner.Commands;

public interface ISyncPartnerBusinessesCommand
{
    /// <summary>
    /// Does what is due for every business: drops requests that nobody answered, sends invitations that were waiting,
    /// locks the accounts of people whose leaving date has come, tells students who are about to leave, updates family
    /// vaults, tells owners about new requests, and queues events for the portal about anything that has changed.
    /// </summary>
    Task SyncAllAsync();
}

public class SyncPartnerBusinessesCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository,
    IPartnerEventRepository partnerEventRepository,
    IPartnerContextQuery partnerContextQuery,
    IPartnerBusinessDetailsQuery partnerBusinessDetailsQuery,
    IPartnerManualApprovalRepository partnerManualApprovalRepository,
    IApplyPartnerMemberCommand applyPartnerMemberCommand,
    IApprovePartnerRequestsCommand approvePartnerRequestsCommand,
    IInvitePartnerFirstOwnerCommand inviteFirstOwnerCommand,
    ISyncPartnerFamiliesCommand syncFamiliesCommand,
    IPartnerMailService partnerMailService,
    PartnerBusinessLock partnerBusinessLock,
    IOptions<PartnerSettings> settings,
    TimeProvider timeProvider,
    ILogger<SyncPartnerBusinessesCommand> logger) : ISyncPartnerBusinessesCommand
{
    private const string _approvedByJam = "JAM IT & Design";

    public async Task SyncAllAsync()
    {
        foreach (var business in await partnerBusinessRepository.GetManyAsync())
        {
            // Revision 0 means that creating the business was interrupted, and the portal will send it again.
            if (business.Revision == 0)
            {
                continue;
            }

            try
            {
                await SyncAsync(business.ExternalId);
            }
            catch (Exception exception)
            {
                // One business must not hold up the others.
                logger.LogError(exception, "Updating partner business {BusinessId} failed.", business.Id);
            }
        }
    }

    private async Task SyncAsync(string externalId)
    {
        using var _ = await partnerBusinessLock.AcquireAsync(externalId);

        var business = (await partnerBusinessRepository.GetByExternalIdAsync(externalId))!;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (business.PendingExpirationDate <= now)
        {
            business.ClearPending();
            await partnerBusinessRepository.ReplaceAsync(business);
        }

        await inviteFirstOwnerCommand.InviteIfReadyAsync(business);

        var context = await partnerContextQuery.GetAsync(business);
        await CarryOutManualApprovalsAsync(context, now);
        foreach (var member in context.Members)
        {
            try
            {
                await SyncAsync(context, member, now);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Updating partner member {MemberId} failed.", member.Id);
            }
        }

        await syncFamiliesCommand.SyncAsync(context);
        await NotifyOwnersAsync(context);
        await QueueEventsAsync(context, now);
    }

    /// <summary>
    /// The admin site is a separate process, which the lock does not cover, so this does what JAM staff approved there.
    /// </summary>
    private async Task CarryOutManualApprovalsAsync(PartnerContext context, DateTime now)
    {
        var approvals = await partnerManualApprovalRepository.GetManyByPartnerBusinessIdAsync(context.Business.Id);
        foreach (var approval in approvals.Where(a => a.ProcessedDate is null))
        {
            try
            {
                approval.Problem = (await CarryOutAsync(context, approval, now))?.Message;
                approval.ProcessedDate = now;
                await partnerManualApprovalRepository.UpdateOutcomeAsync(approval);
            }
            catch (Exception exception)
            {
                // It is tried again the next time, and must not hold up the rest.
                logger.LogError(exception, "Carrying out partner approval {ApprovalId} failed.", approval.Id);
            }
        }
    }

    private async Task<Error?> CarryOutAsync(PartnerContext context, PartnerManualApproval approval, DateTime now)
    {
        var request = PartnerRequest.GetAll(context, null)
            .FirstOrDefault(r => r.Id == approval.RequestId && r.Version == approval.RequestVersion);
        var expires = request?.Member is null
            ? context.Business.PendingExpirationDate
            : request.Member.PendingExpirationDate;
        return request is null || expires <= now
            ? new PartnerRequestChanged()
            : (await approvePartnerRequestsCommand.ApproveAsync(context, [request], _approvedByJam)).Single().Error;
    }

    private async Task SyncAsync(PartnerContext context, PartnerMember member, DateTime now)
    {
        // Revision 0 means that adding the person was interrupted, and the portal will send them again.
        if (member.Revision == 0)
        {
            return;
        }

        var before = JsonSerializer.Serialize(member);
        if (member.PendingExpirationDate <= now)
        {
            member.DropPending();
        }

        if (member.NewEmailRequestedDate?.AddDays(PartnerEmailChangeTokenable.DaysToAnswer) <= now)
        {
            member.ClearNewEmail();
        }

        try
        {
            var error = await applyPartnerMemberCommand.ApplyAsync(context, member);
            if (error is not null)
            {
                logger.LogWarning("Partner member {MemberId} could not be updated: {Reason}",
                    member.Id, error.GetType().Name);
            }

            await SendLeavingEmailAsync(context, member, now);
        }
        finally
        {
            // What was done before a failure still has to be remembered.
            if (JsonSerializer.Serialize(member) != before)
            {
                member.RevisionDate = now;
                await partnerMemberRepository.ReplaceAsync(member);
            }
        }
    }

    private async Task SendLeavingEmailAsync(PartnerContext context, PartnerMember member, DateTime now)
    {
        if (member.GetLeavingEmailDue(now) is not { } days || context.GetOrganizationUser(member)?.UserId is null)
        {
            return;
        }

        await partnerMailService.SendStudentLeavingAsync(member, context.Business.Name);
        member.LeavingEmailDays = days;
        member.LeavingEmailLeavesAt = member.LeavesAt;
    }

    private async Task NotifyOwnersAsync(PartnerContext context)
    {
        var business = context.Business;
        var owners = context.GetOwnerEmails();
        var notifyBusiness = business.HasPending() && !business.PendingNotified;
        var members = context.Members.Where(m => m.PendingChange is not null && !m.PendingNotified).ToList();
        if (!context.HasOwners || owners.Count == 0 || (!notifyBusiness && members.Count == 0))
        {
            return;
        }

        await partnerMailService.SendApprovalNeededAsync(owners, business,
        [
            .. notifyBusiness ? PartnerRequestText.Describe(business) : [],
            .. members.SelectMany(m => PartnerRequestText.Describe(context, m)),
        ]);

        if (notifyBusiness)
        {
            business.PendingNotified = true;
            await partnerBusinessRepository.ReplaceAsync(business);
        }

        foreach (var member in members)
        {
            member.PendingNotified = true;
            await partnerMemberRepository.ReplaceAsync(member);
        }
    }

    private async Task QueueEventsAsync(PartnerContext context, DateTime now)
    {
        var business = context.Business;
        var details = await partnerBusinessDetailsQuery.GetAsync(business);
        var state = Hash(new
        {
            business.Status,
            details.VaultState,
            Domains = details.Domains.Where(d => d.Verified).Select(d => d.Name),
            SharedVaults = context.SharedVaults.OrderBy(v => v.CollectionId)
                .Select(v => new { v.CollectionId, v.Name, v.StudentsAllowed }),
            business.PendingRequestedDate,
        });
        if (business.NotifiedState != state)
        {
            await QueueEventAsync(business, null, now);
            business.NotifiedState = state;
            await partnerBusinessRepository.ReplaceAsync(business);
        }

        foreach (var member in context.Members.Where(m => m.Revision > 0))
        {
            state = Hash(new
            {
                VaultState = context.GetVaultState(member, now),
                FamilyVaultState = context.GetFamilyVaultState(member, now),
                Role = context.GetRole(member),
                member.Email,
                member.NewEmail,
                member.PendingRequestedDate,
            });
            if (member.NotifiedState != state)
            {
                await QueueEventAsync(business, member, now);
                member.NotifiedState = state;
                await partnerMemberRepository.ReplaceAsync(member);
            }
        }
    }

    /// <summary>
    /// The event is queued before the state is recorded, so a failure in between sends it twice instead of not at all.
    /// </summary>
    private async Task QueueEventAsync(PartnerBusiness business, PartnerMember? member, DateTime now)
    {
        if (settings.Value.SendsEvents)
        {
            await partnerEventRepository.CreateAsync(new PartnerEvent
            {
                BusinessExternalId = business.ExternalId,
                MemberExternalId = member?.ExternalId,
                NextAttemptDate = now,
                CreationDate = now,
            });
        }
    }

    private static string Hash(object state) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state)));
}
