using Bit.Core.Partner.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Repositories;

public interface IPartnerFamilyClaimRepository : IRepository<PartnerFamilyClaim, Guid>
{
    Task<PartnerFamilyClaim?> GetByOrganizationIdAsync(Guid organizationId);

    Task<ICollection<PartnerFamilyClaim>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId);
}
