using System.Text.Json.Serialization;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;

namespace Bit.Api.Partner.Models;

public class PartnerBusinessResponseModel(PartnerBusinessDetails details)
{
    public string BusinessId { get; } = details.Business.ExternalId;
    public long Revision { get; } = details.Business.Revision;

    [JsonConverter(typeof(PartnerEnumConverter<PartnerBusinessStatus>))]
    public PartnerBusinessStatus Status { get; } = details.Business.Status;

    [JsonConverter(typeof(PartnerEnumConverter<PartnerVaultState>))]
    public PartnerVaultState VaultState { get; } = details.VaultState;
    public int SeatsUsed { get; } = details.SeatsUsed;

    public int StudentSeatsUsed { get; } = details.StudentSeatsUsed;
    public IReadOnlyList<PartnerDomain> Domains { get; } = details.Domains;

    /// <summary>A change that waits for an owner.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public PartnerPendingModel? Pending { get; } = details.Business.HasPending()
        ? new PartnerPendingModel(
            details.Business.PendingClose ? PartnerPendingChange.Closed : PartnerPendingChange.Domain,
            details.Business.PendingClose ? PartnerPendingReason.Closing : PartnerPendingReason.NewDomain,
            details.Business.PendingRequestedDate!.Value,
            details.Business.PendingExpirationDate!.Value)
        : null;
    public PartnerBusinessLinks Links { get; } = new(details.MembersUrl, details.ApprovalsUrl, details.ConfirmDomainsUrl);
}

public record PartnerBusinessLinks(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Members,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Approvals,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ConfirmDomains);
