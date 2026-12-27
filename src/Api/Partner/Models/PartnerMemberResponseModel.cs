using System.Text.Json.Serialization;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;

namespace Bit.Api.Partner.Models;

public class PartnerMemberResponseModel(PartnerMemberDetails details)
{
    public string StaffId { get; } = details.Member.ExternalId;
    public long Revision { get; } = details.Member.Revision;

    [JsonConverter(typeof(PartnerEnumConverter<PartnerMemberStatus>))]
    public PartnerMemberStatus Status { get; } = details.Member.Status;

    /// <summary>The address in force, which may not be the one the portal last sent.</summary>
    public string WorkEmail { get; } = details.Member.Email;

    /// <summary>The role in force, so that the portal can tell whether a change of role was approved.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    [JsonConverter(typeof(PartnerEnumConverter<OrganizationUserType>))]
    public OrganizationUserType? Role { get; } = details.Role;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EmailChange { get; } = details.Member.NewEmail is null ? null : "waiting_for_person";
    public PartnerWorkVaultModel WorkVault { get; } = new(
        details.VaultState, [.. details.Member.GetSharedVaults().Select(v => v.Id)]);
    public PartnerFamilyVaultModel FamilyVault { get; } = new(details.FamilyVaultState);

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public PartnerPendingModel? Pending { get; } = details.Member.PendingChange is { } change
        ? new PartnerPendingModel(change, details.Member.PendingReason!.Value,
            details.Member.PendingRequestedDate!.Value, details.Member.PendingExpirationDate!.Value)
        : null;
}

public record PartnerWorkVaultModel(
    [property: JsonConverter(typeof(PartnerEnumConverter<PartnerMemberVaultState>))] PartnerMemberVaultState State,
    IReadOnlyList<Guid> SharedVaultIds);

public record PartnerFamilyVaultModel(
    [property: JsonConverter(typeof(PartnerEnumConverter<PartnerFamilyVaultState>))] PartnerFamilyVaultState State);

public record PartnerPendingModel(
    [property: JsonConverter(typeof(PartnerEnumConverter<PartnerPendingChange>))] PartnerPendingChange Change,
    [property: JsonConverter(typeof(PartnerEnumConverter<PartnerPendingReason>))] PartnerPendingReason Reason,
    DateTime RequestedAt,
    DateTime ExpiresAt);

public class PartnerMemberPageResponseModel(PartnerMemberPage page)
{
    public IReadOnlyList<PartnerMemberResponseModel> Staff { get; } =
        [.. page.Members.Select(m => new PartnerMemberResponseModel(m))];

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? NextCursor { get; } = page.NextCursor;
}

public class PartnerSharedVaultsResponseModel(IEnumerable<PartnerSharedVault> sharedVaults)
{
    public IReadOnlyList<PartnerSharedVaultModel> SharedVaults { get; } =
        [.. sharedVaults.Select(v => new PartnerSharedVaultModel(v.CollectionId, v.Name, v.StudentsAllowed))];
}

public record PartnerSharedVaultModel(Guid Id, string Name, bool StudentsAllowed);
