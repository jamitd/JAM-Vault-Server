using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;

namespace Bit.Core.Partner.Queries;

public interface IPartnerStudentsQuery
{
    /// <summary>
    /// The IDs of the organization's members who are students. A student must be enrolled in account recovery and can
    /// only have the role of user. Empty for an organization that the customer portal does not manage.
    /// </summary>
    Task<IReadOnlySet<Guid>> GetOrganizationUserIdsAsync(Guid organizationId);
}

public class PartnerStudentsQuery(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository) : IPartnerStudentsQuery
{
    public async Task<IReadOnlySet<Guid>> GetOrganizationUserIdsAsync(Guid organizationId)
    {
        var business = await partnerBusinessRepository.GetByOrganizationIdAsync(organizationId);
        if (business is null)
        {
            return new HashSet<Guid>();
        }

        var members = await partnerMemberRepository.GetManyByPartnerBusinessIdAsync(business.Id);
        return members
            .Where(m => m.Type == PartnerMemberType.Student)
            .Select(m => m.OrganizationUserId)
            .OfType<Guid>()
            .ToHashSet();
    }
}
