using Bit.Core.Partner.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Repositories;

public interface IPartnerMemberRepository : IRepository<PartnerMember, Guid>
{
    Task<PartnerMember?> GetByExternalIdAsync(Guid partnerBusinessId, string externalId);

    Task<ICollection<PartnerMember>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId);
}
