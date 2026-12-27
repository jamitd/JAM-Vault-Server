using Bit.Core.Entities;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;

namespace Bit.Core.Partner.Queries;

public interface IPartnerRequestsQuery
{
    /// <summary>
    /// What waits for an owner of the organization, or null when the user is not an owner or the customer portal does
    /// not manage the organization.
    /// </summary>
    Task<PartnerRequests?> GetAsync(Guid organizationId, User user);
}

public record PartnerRequests(PartnerContext Context, IReadOnlyList<PartnerRequest> Requests);

public class PartnerRequestsQuery(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerContextQuery partnerContextQuery) : IPartnerRequestsQuery
{
    public async Task<PartnerRequests?> GetAsync(Guid organizationId, User user)
    {
        var business = await partnerBusinessRepository.GetByOrganizationIdAsync(organizationId);
        if (business is null)
        {
            return null;
        }

        var context = await partnerContextQuery.GetAsync(business);
        return context.IsOwner(user.Id) ? new PartnerRequests(context, PartnerRequest.GetAll(context, user)) : null;
    }
}
