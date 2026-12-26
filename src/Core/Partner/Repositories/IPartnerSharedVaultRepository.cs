using Bit.Core.Partner.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Repositories;

public interface IPartnerSharedVaultRepository : IRepository<PartnerSharedVault, Guid>
{
    Task<ICollection<PartnerSharedVault>> GetManyByOrganizationIdAsync(Guid organizationId);
}
