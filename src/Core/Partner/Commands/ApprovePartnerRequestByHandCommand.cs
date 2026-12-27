using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using OneOf.Types;

namespace Bit.Core.Partner.Commands;

/// <summary>
/// Approves, as JAM staff, what the customer portal asked for, for when no owner of the business can be reached.
/// </summary>
/// <remarks>
/// Only the admin site may use this, and never the portal's API. It only records the approval. The API's background
/// job carries it out within a minute and tells every owner.
/// </remarks>
public interface IApprovePartnerRequestByHandCommand
{
    /// <param name="answer">The request, and the version of it that was shown.</param>
    /// <param name="reason">How JAM checked with the business.</param>
    /// <param name="approvedBy">The email address of the member of JAM staff.</param>
    Task<CommandResult> ApproveAsync(
        string businessExternalId, PartnerRequestAnswer answer, string reason, string approvedBy);
}

public class ApprovePartnerRequestByHandCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerManualApprovalRepository partnerManualApprovalRepository,
    IPartnerContextQuery partnerContextQuery,
    TimeProvider timeProvider) : IApprovePartnerRequestByHandCommand
{
    public const int MinReasonLength = 10;
    public const int MaxReasonLength = 500;
    private const int _maxDescriptionLength = 2000;

    public async Task<CommandResult> ApproveAsync(
        string businessExternalId, PartnerRequestAnswer answer, string reason, string approvedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(approvedBy);

        reason = reason.Trim();
        if (reason.Length is < MinReasonLength or > MaxReasonLength)
        {
            return new PartnerInvalidRequest(
                $"Say how you checked with the business, in {MinReasonLength} to {MaxReasonLength} characters.");
        }

        var business = await partnerBusinessRepository.GetByExternalIdAsync(businessExternalId);
        if (business is null)
        {
            return new PartnerRequestChanged();
        }

        var context = await partnerContextQuery.GetAsync(business);
        var request = PartnerRequest.GetAll(context, null).FirstOrDefault(r => r.Id == answer.Id);
        if (request is null || request.Version != answer.Version)
        {
            return new PartnerRequestChanged();
        }

        var approvals = await partnerManualApprovalRepository.GetManyByPartnerBusinessIdAsync(business.Id);
        if (approvals.Any(a =>
            a.ProcessedDate is null && a.RequestId == request.Id && a.RequestVersion == request.Version))
        {
            return new None();
        }

        var description = string.Join(" ", PartnerRequestText.Describe(context, request));
        await partnerManualApprovalRepository.CreateAsync(new PartnerManualApproval
        {
            PartnerBusinessId = business.Id,
            RequestId = request.Id,
            RequestVersion = request.Version,
            Description = description.Length > _maxDescriptionLength ? description[.._maxDescriptionLength] : description,
            Reason = reason,
            ApprovedBy = approvedBy,
            CreationDate = timeProvider.GetUtcNow().UtcDateTime,
        });
        return new None();
    }
}
