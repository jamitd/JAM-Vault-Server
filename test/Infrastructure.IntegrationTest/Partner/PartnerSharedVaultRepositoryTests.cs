using Bit.Core.Entities;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Infrastructure.IntegrationTest.AdminConsole;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Partner;

public class PartnerSharedVaultRepositoryTests
{
    [Theory, DatabaseData]
    public async Task GetMany_ReturnsTheOrganizationsOwn_AndDeletingTheCollectionRemovesIt(
        IPartnerSharedVaultRepository repository, IOrganizationRepository organizationRepository,
        ICollectionRepository collectionRepository)
    {
        var organization = await organizationRepository.CreateTestOrganizationAsync();
        var other = await organizationRepository.CreateTestOrganizationAsync();
        var collection = await CreateCollectionAsync(collectionRepository, organization.Id);
        var otherCollection = await CreateCollectionAsync(collectionRepository, other.Id);
        var sharedVault = await repository.CreateAsync(Create(collection));
        await repository.CreateAsync(Create(otherCollection));

        sharedVault.Name = "Finance & Payroll";
        sharedVault.CanEdit = true;
        sharedVault.StudentsAllowed = true;
        await repository.ReplaceAsync(sharedVault);

        var actual = Assert.Single(await repository.GetManyByOrganizationIdAsync(organization.Id));
        Assert.Equivalent(sharedVault, actual, strict: true);

        await collectionRepository.DeleteAsync(collection);
        Assert.Empty(await repository.GetManyByOrganizationIdAsync(organization.Id));
        Assert.Single(await repository.GetManyByOrganizationIdAsync(other.Id));

        await organizationRepository.DeleteAsync(organization);
        await organizationRepository.DeleteAsync(other);
    }

    private static PartnerSharedVault Create(Collection collection) => new()
    {
        CollectionId = collection.Id,
        Name = "Shared",
        CreationDate = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc),
        RevisionDate = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc),
    };

    private static async Task<Collection> CreateCollectionAsync(
        ICollectionRepository repository, Guid organizationId)
    {
        var collection = new Collection { OrganizationId = organizationId, Name = "encrypted" };
        await repository.CreateAsync(collection);
        return collection;
    }
}
