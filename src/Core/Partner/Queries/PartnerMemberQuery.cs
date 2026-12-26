using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;

namespace Bit.Core.Partner.Queries;

/// <param name="NextCursor">Null on the last page.</param>
public record PartnerMemberPage(IReadOnlyList<PartnerMemberDetails> Members, string? NextCursor);

public interface IPartnerMemberQuery
{
    /// <returns>Null when there is no such business or person.</returns>
    Task<PartnerMemberDetails?> GetAsync(string businessExternalId, string externalId);

    /// <param name="cursor">The last ID of the page before, or null for the first page.</param>
    /// <returns>Null when there is no such business.</returns>
    Task<PartnerMemberPage?> GetPageAsync(string businessExternalId, string? cursor);

    /// <returns>Null when there is no such business.</returns>
    Task<IReadOnlyList<PartnerSharedVault>?> GetSharedVaultsAsync(string businessExternalId);
}

public class PartnerMemberQuery(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerSharedVaultRepository partnerSharedVaultRepository,
    IPartnerContextQuery partnerContextQuery,
    TimeProvider timeProvider) : IPartnerMemberQuery
{
    public const int PageSize = 200;

    public async Task<PartnerMemberDetails?> GetAsync(string businessExternalId, string externalId)
    {
        var context = await GetContextAsync(businessExternalId);
        var member = context?.Members.FirstOrDefault(m => m.ExternalId == externalId && m.Revision > 0);
        return member is null ? null : context!.GetDetails(member, timeProvider.GetUtcNow().UtcDateTime);
    }

    public async Task<PartnerMemberPage?> GetPageAsync(string businessExternalId, string? cursor)
    {
        var context = await GetContextAsync(businessExternalId);
        if (context is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var members = context.Members
            .Where(m => m.Revision > 0 && (cursor is null || string.CompareOrdinal(m.ExternalId, cursor) > 0))
            .OrderBy(m => m.ExternalId, StringComparer.Ordinal)
            .Take(PageSize + 1)
            .ToList();
        var page = members.Take(PageSize).Select(m => context.GetDetails(m, now)).ToList();
        return new PartnerMemberPage(page, members.Count > PageSize ? page[^1].Member.ExternalId : null);
    }

    public async Task<IReadOnlyList<PartnerSharedVault>?> GetSharedVaultsAsync(string businessExternalId)
    {
        var business = await GetBusinessAsync(businessExternalId);
        return business is null
            ? null
            : [.. (await partnerSharedVaultRepository.GetManyByOrganizationIdAsync(business.OrganizationId))
                .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(v => v.CollectionId)];
    }

    private async Task<PartnerContext?> GetContextAsync(string businessExternalId)
    {
        var business = await GetBusinessAsync(businessExternalId);
        return business is null ? null : await partnerContextQuery.GetAsync(business);
    }

    private async Task<PartnerBusiness?> GetBusinessAsync(string businessExternalId)
    {
        var business = await partnerBusinessRepository.GetByExternalIdAsync(businessExternalId);
        return business is null || business.Revision == 0 ? null : business;
    }
}
