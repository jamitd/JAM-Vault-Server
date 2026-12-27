using Bit.Core.Partner.Entities;

namespace Bit.Core.Partner.Repositories;

public interface IPartnerManualApprovalRepository
{
    Task CreateAsync(PartnerManualApproval approval);

    /// <summary>Records the outcome. Everything else stays as it was approved.</summary>
    Task UpdateOutcomeAsync(PartnerManualApproval approval);

    /// <returns>Oldest first.</returns>
    Task<ICollection<PartnerManualApproval>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId);
}
