using Bit.Core.Partner.Queries;

namespace Bit.Admin.Models;

/// <param name="BusinessId">Null when every business is shown.</param>
public record PartnerDomainsModel(string? BusinessId, IReadOnlyList<PartnerWaitingDomain> Domains);
