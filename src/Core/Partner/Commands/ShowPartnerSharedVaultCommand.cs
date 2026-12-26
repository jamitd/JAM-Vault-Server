using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using OneOf.Types;

namespace Bit.Core.Partner.Commands;

/// <param name="Name">A readable copy of the name, which only the business's own device can make.</param>
public record ShowPartnerSharedVaultRequest(
    Guid OrganizationId, Guid CollectionId, string Name, bool CanEdit, bool StudentsAllowed);

public interface IShowPartnerSharedVaultCommand
{
    /// <summary>Puts a shared vault on the customer portal's list, or changes how it is shown there.</summary>
    Task<CommandResult<PartnerSharedVault>> ShowAsync(ShowPartnerSharedVaultRequest request);

    /// <summary>Takes a shared vault off the customer portal's list. The people who are in it stay in it.</summary>
    Task<CommandResult> HideAsync(Guid organizationId, Guid collectionId);
}

public class ShowPartnerSharedVaultCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerSharedVaultRepository partnerSharedVaultRepository,
    ICollectionRepository collectionRepository,
    PartnerBusinessLock partnerBusinessLock,
    TimeProvider timeProvider) : IShowPartnerSharedVaultCommand
{
    public async Task<CommandResult<PartnerSharedVault>> ShowAsync(ShowPartnerSharedVaultRequest request)
    {
        var business = await partnerBusinessRepository.GetByOrganizationIdAsync(request.OrganizationId);
        var collection = await collectionRepository.GetByIdAsync(request.CollectionId);
        if (business is null || collection is not { Type: CollectionType.SharedCollection } ||
            collection.OrganizationId != request.OrganizationId)
        {
            return new PartnerNotFound();
        }

        using var _ = await partnerBusinessLock.AcquireAsync(business.ExternalId);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var existing = await FindAsync(request.OrganizationId, request.CollectionId);
        var sharedVault = existing ?? new PartnerSharedVault { CollectionId = request.CollectionId, CreationDate = now };
        sharedVault.Name = request.Name;
        sharedVault.CanEdit = request.CanEdit;
        sharedVault.StudentsAllowed = request.StudentsAllowed;
        sharedVault.RevisionDate = now;
        if (existing is null)
        {
            await partnerSharedVaultRepository.CreateAsync(sharedVault);
        }
        else
        {
            await partnerSharedVaultRepository.ReplaceAsync(sharedVault);
        }

        return sharedVault;
    }

    public async Task<CommandResult> HideAsync(Guid organizationId, Guid collectionId)
    {
        var business = await partnerBusinessRepository.GetByOrganizationIdAsync(organizationId);
        if (business is null)
        {
            return new PartnerNotFound();
        }

        using var _ = await partnerBusinessLock.AcquireAsync(business.ExternalId);
        if (await FindAsync(organizationId, collectionId) is { } sharedVault)
        {
            await partnerSharedVaultRepository.DeleteAsync(sharedVault);
        }

        return new None();
    }

    private async Task<PartnerSharedVault?> FindAsync(Guid organizationId, Guid collectionId) =>
        (await partnerSharedVaultRepository.GetManyByOrganizationIdAsync(organizationId))
        .FirstOrDefault(v => v.CollectionId == collectionId);
}
