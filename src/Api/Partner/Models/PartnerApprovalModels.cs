using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Bit.Core.Auth.Enums;
using Bit.Core.Enums;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;

namespace Bit.Api.Partner.Models;

/// <summary>What the customer portal has asked for and the business's owners have to answer.</summary>
public class PartnerApprovalsResponseModel(PartnerRequests requests, IReadOnlyList<TwoFactorProviderType> providers)
{
    /// <summary>The owner's own kinds of two-step login that they can approve with. Empty when they have none.</summary>
    public IReadOnlyList<TwoFactorProviderType> TwoFactorProviders { get; } = providers;
    public IReadOnlyList<PartnerApprovalModel> Requests { get; } =
        [.. requests.Requests.Select(r => new PartnerApprovalModel(requests.Context, r))];
}

public class PartnerApprovalModel
{
    public PartnerApprovalModel(PartnerContext context, PartnerRequest request)
    {
        Id = request.Id;
        Version = request.Version;
        IsAboutYou = request.IsAboutViewer;
        if (request.Member is not { } member)
        {
            var business = context.Business;
            Change = business.PendingClose ? PartnerPendingChange.Closed : PartnerPendingChange.Domain;
            Reason = business.PendingClose ? PartnerPendingReason.Closing : PartnerPendingReason.NewDomain;
            RequestedAt = business.PendingRequestedDate!.Value;
            ExpiresAt = business.PendingExpirationDate!.Value;
            CurrentDomains = business.GetEmailDomains();
            NewDomains = business.GetPendingDomains();
            return;
        }

        Change = member.PendingChange!.Value;
        Reason = member.PendingReason!.Value;
        RequestedAt = member.PendingRequestedDate!.Value;
        ExpiresAt = member.PendingExpirationDate!.Value;
        Name = member.Name;
        Email = member.Email;
        IsStudent = member.Type == PartnerMemberType.Student;
        CurrentRole = context.GetOrganizationUser(member)?.Type;
        NewRole = member.PendingRole;
        NewEmail = member.PendingEmail;
        LeavesAt = member.PendingLeavesAt;
    }

    public string Id { get; }

    /// <summary>Has to be sent back with the answer.</summary>
    public string Version { get; }

    [JsonConverter(typeof(PartnerEnumConverter<PartnerPendingChange>))]
    public PartnerPendingChange Change { get; }

    [JsonConverter(typeof(PartnerEnumConverter<PartnerPendingReason>))]
    public PartnerPendingReason Reason { get; }
    public DateTime RequestedAt { get; }
    public DateTime ExpiresAt { get; }

    /// <summary>Another owner has to answer a request that is about the owner who is looking.</summary>
    public bool IsAboutYou { get; }
    public string? Name { get; }
    public string? Email { get; }
    public bool IsStudent { get; }

    /// <summary>Null when the person has not been invited yet.</summary>
    public OrganizationUserType? CurrentRole { get; }
    public OrganizationUserType? NewRole { get; }
    public string? NewEmail { get; }
    public DateTime? LeavesAt { get; }
    public IReadOnlyList<string> CurrentDomains { get; } = [];
    public IReadOnlyList<string> NewDomains { get; } = [];
}

public class PartnerApprovalAnswerModel
{
    [Required]
    [StringLength(64)]
    public required string Id { get; set; }

    [Required]
    [StringLength(64)]
    public required string Version { get; set; }
}

public class RefusePartnerRequestsModel
{
    [Required]
    [MinLength(1)]
    [MaxLength(1000)]
    public required List<PartnerApprovalAnswerModel> Requests { get; set; }

    public IReadOnlyList<PartnerRequestAnswer> ToAnswers() =>
        [.. Requests.Select(r => new PartnerRequestAnswer(r.Id, r.Version))];
}

public class ApprovePartnerRequestsModel : RefusePartnerRequestsModel
{
    [Required]
    public TwoFactorProviderType? TwoFactorProvider { get; set; }

    [Required]
    [StringLength(10000)]
    public required string TwoFactorToken { get; set; }
}

public class PartnerApprovalResultsResponseModel(IReadOnlyList<PartnerRequestResult> results)
{
    public IReadOnlyList<PartnerApprovalResultModel> Results { get; } = [.. results.Select(r =>
        new PartnerApprovalResultModel(r.Id, r.Error is null, (r.Error as PartnerError)?.Code, r.Error?.Message))];
}

public record PartnerApprovalResultModel(string Id, bool Done, string? Code, string? Message);
