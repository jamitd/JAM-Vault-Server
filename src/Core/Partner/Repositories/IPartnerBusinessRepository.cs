using Bit.Core.Partner.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Repositories;

public interface IPartnerBusinessRepository : IRepository<PartnerBusiness, Guid>
{
    Task<PartnerBusiness?> GetByExternalIdAsync(string externalId);

    Task<PartnerBusiness?> GetByOrganizationIdAsync(Guid organizationId);

    Task<ICollection<PartnerBusiness>> GetManyAsync();

    /// <summary>
    /// The businesses that have a domain that is not verified, or a first owner who has not been invited.
    /// </summary>
    Task<ICollection<PartnerBusiness>> GetManyWaitingForDomainAsync();
}
