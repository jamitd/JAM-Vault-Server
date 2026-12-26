using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;

namespace Bit.Core.Partner.Models;

/// <param name="DnsTxtValue">Null until the business has an organization to trust the domain for.</param>
public record PartnerDomain(string Name, bool Verified, string? DnsTxtValue);

/// <param name="MembersUrl">Null until the first owner has finished setup.</param>
/// <param name="ApprovalsUrl">Null until the first owner has finished setup.</param>
/// <param name="ConfirmDomainsUrl">For JAM staff only. Null when no domain is waiting.</param>
public record PartnerBusinessDetails(
    PartnerBusiness Business,
    PartnerVaultState VaultState,
    int SeatsUsed,
    int StudentSeatsUsed,
    IReadOnlyList<PartnerDomain> Domains,
    string? MembersUrl,
    string? ApprovalsUrl,
    string? ConfirmDomainsUrl);
