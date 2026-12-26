using Bit.Core.Partner.Entities;

namespace Bit.Core.Partner.Repositories;

public interface IPartnerDomainConfirmationRepository
{
    Task CreateAsync(PartnerDomainConfirmation confirmation);

    /// <returns>Oldest first.</returns>
    Task<ICollection<PartnerDomainConfirmation>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId);
}
