using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;

namespace Bit.Core.Partner.Queries;

/// <param name="ApprovedBy">The member of JAM staff who has approved it, while the background job gets to it.</param>
/// <param name="Problem">Why it could not be carried out the last time that JAM staff approved it.</param>
public record PartnerWaitingRequest(
    string Id, string Version, IReadOnlyList<string> Description, DateTime? RequestedDate, DateTime? ExpirationDate,
    string? ApprovedBy, string? Problem);

public record PartnerBusinessWaitingRequests(
    string BusinessExternalId, string BusinessName, IReadOnlyList<string> OwnerEmails,
    IReadOnlyList<PartnerWaitingRequest> Requests);

/// <summary>Lists, for JAM staff, what waits for an owner of any business.</summary>
public interface IPartnerWaitingRequestsQuery
{
    Task<IReadOnlyList<PartnerBusinessWaitingRequests>> GetAsync();
}

public class PartnerWaitingRequestsQuery(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerManualApprovalRepository partnerManualApprovalRepository,
    IPartnerContextQuery partnerContextQuery) : IPartnerWaitingRequestsQuery
{
    public async Task<IReadOnlyList<PartnerBusinessWaitingRequests>> GetAsync()
    {
        var results = new List<PartnerBusinessWaitingRequests>();
        foreach (var business in await partnerBusinessRepository.GetManyAsync())
        {
            var context = await partnerContextQuery.GetAsync(business);
            var requests = PartnerRequest.GetAll(context, null);
            if (requests.Count == 0)
            {
                continue;
            }

            var approvals = await partnerManualApprovalRepository.GetManyByPartnerBusinessIdAsync(business.Id);
            results.Add(new PartnerBusinessWaitingRequests(
                business.ExternalId,
                business.Name,
                context.GetOwnerEmails(),
                [
                    .. requests.Select(request =>
                    {
                        var approval = approvals.LastOrDefault(a =>
                            a.RequestId == request.Id && a.RequestVersion == request.Version);
                        return new PartnerWaitingRequest(
                            request.Id,
                            request.Version,
                            PartnerRequestText.Describe(context, request),
                            request.Member is null ? business.PendingRequestedDate : request.Member.PendingRequestedDate,
                            request.Member is null ? business.PendingExpirationDate : request.Member.PendingExpirationDate,
                            approval is { ProcessedDate: null } ? approval.ApprovedBy : null,
                            approval?.Problem);
                    }),
                ]));
        }

        return [.. results.OrderBy(r => r.BusinessName, StringComparer.OrdinalIgnoreCase)];
    }
}
