using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Queries;

/// <param name="FirstOwnerEmail">Null once the first owner has been invited.</param>
public record PartnerWaitingDomain(
    Guid DomainId, string DomainName, string BusinessExternalId, string BusinessName, string? FirstOwnerEmail,
    DateTime CreationDate);

/// <summary>Lists the domains that JAM staff can confirm.</summary>
public interface IPartnerWaitingDomainsQuery
{
    /// <param name="businessExternalId">Null for every business.</param>
    Task<IReadOnlyList<PartnerWaitingDomain>> GetAsync(string? businessExternalId);
}

public class PartnerWaitingDomainsQuery(
    IPartnerBusinessRepository partnerBusinessRepository,
    IOrganizationDomainRepository organizationDomainRepository) : IPartnerWaitingDomainsQuery
{
    public async Task<IReadOnlyList<PartnerWaitingDomain>> GetAsync(string? businessExternalId)
    {
        var waiting = new List<PartnerWaitingDomain>();
        foreach (var business in await GetBusinessesAsync(businessExternalId))
        {
            var domains = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(business.OrganizationId);
            waiting.AddRange(domains.Where(d => d.VerifiedDate is null).Select(d => new PartnerWaitingDomain(
                d.Id, d.DomainName, business.ExternalId, business.Name, business.FirstOwnerEmail, d.CreationDate)));
        }

        return [.. waiting.OrderBy(d => d.BusinessName, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.DomainName)];
    }

    private async Task<IEnumerable<PartnerBusiness>> GetBusinessesAsync(string? businessExternalId)
    {
        if (businessExternalId is null)
        {
            return await partnerBusinessRepository.GetManyWaitingForDomainAsync();
        }

        var business = await partnerBusinessRepository.GetByExternalIdAsync(businessExternalId);
        return business is null ? [] : [business];
    }
}
