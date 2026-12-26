using Bit.Core.Entities;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Infrastructure.IntegrationTest.AdminConsole;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Partner;

public class PartnerBusinessRepositoryTests
{
    [Theory, DatabaseData]
    public async Task CreateReplaceAndDelete_RoundTrips(IPartnerBusinessRepository repository)
    {
        var business = await repository.CreateAsync(CreateBusiness($"biz_{Guid.NewGuid():N}"));

        business.Revision = long.MaxValue;
        business.Name = "Café & Sons";
        business.Status = PartnerBusinessStatus.Suspended;
        business.Seats = 12;
        business.StudentSeats = 60;
        business.FirstOwnerStaffId = "staff_1";
        business.FirstOwnerEmail = "owner@example.com";
        business.FamilyOffer = PartnerFamilyOffer.HalfPrice;
        business.SetEmailDomains(["example.com", "example.co.uk"]);
        business.SetPending(close: true, ["new.example"], new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        business.PendingNotified = true;
        business.ClosedDate = new DateTime(2027, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        business.NotifiedState = "state";
        business.RequestHash = "hash";
        await repository.ReplaceAsync(business);

        var actual = await repository.GetByExternalIdAsync(business.ExternalId);
        Assert.NotNull(actual);
        Assert.Equal(business.Id, actual.Id);
        Assert.Equal(business.OrganizationId, actual.OrganizationId);
        Assert.Equal(long.MaxValue, actual.Revision);
        Assert.Equal("Café & Sons", actual.Name);
        Assert.Equal(PartnerBusinessStatus.Suspended, actual.Status);
        Assert.Equal(12, actual.Seats);
        Assert.Equal(60, actual.StudentSeats);
        Assert.Equal("staff_1", actual.FirstOwnerStaffId);
        Assert.Equal("owner@example.com", actual.FirstOwnerEmail);
        Assert.Equal(PartnerFamilyOffer.HalfPrice, actual.FamilyOffer);
        Assert.Equal(["example.co.uk", "example.com"], actual.GetEmailDomains());

        Assert.True(actual.PendingClose);
        Assert.Equal(["new.example"], actual.GetPendingDomains());
        Assert.Equal(business.PendingRequestedDate, actual.PendingRequestedDate);
        Assert.Equal(business.PendingExpirationDate, actual.PendingExpirationDate);
        Assert.True(actual.PendingNotified);
        Assert.Equal(business.ClosedDate, actual.ClosedDate);
        Assert.Equal("state", actual.NotifiedState);
        Assert.Equal("hash", actual.RequestHash);
        Assert.Equal(business.Id, (await repository.GetByOrganizationIdAsync(business.OrganizationId))?.Id);
        Assert.Contains(await repository.GetManyAsync(), b => b.Id == business.Id);

        await repository.DeleteAsync(actual);
        Assert.Null(await repository.GetByIdAsync(business.Id));
    }

    [Theory, DatabaseData]
    public async Task ExternalIds_AreCaseSensitive(IPartnerBusinessRepository repository)
    {
        var id = $"biz_{Guid.NewGuid():N}";
        var lower = await repository.CreateAsync(CreateBusiness(id));

        Assert.Null(await repository.GetByExternalIdAsync(id.ToUpperInvariant()));
        var upper = await repository.CreateAsync(CreateBusiness(id.ToUpperInvariant()));

        Assert.Equal(lower.Id, (await repository.GetByExternalIdAsync(id))!.Id);
        Assert.Equal(upper.Id, (await repository.GetByExternalIdAsync(id.ToUpperInvariant()))!.Id);
    }

    [Theory, DatabaseData]
    public async Task Create_RefusesASecondBusinessWithTheSameExternalId(IPartnerBusinessRepository repository)
    {
        var id = $"biz_{Guid.NewGuid():N}";
        await repository.CreateAsync(CreateBusiness(id));

        await Assert.ThrowsAnyAsync<Exception>(() => repository.CreateAsync(CreateBusiness(id)));
    }

    [Theory, DatabaseData]
    public async Task GetManyWaitingForDomain_ReturnsBusinessesWithSomethingToDo(
        IPartnerBusinessRepository repository,
        IOrganizationRepository organizationRepository,
        IOrganizationDomainRepository domainRepository)
    {
        var ownerWaiting = CreateBusiness($"biz_{Guid.NewGuid():N}");
        ownerWaiting.FirstOwnerEmail = "owner@example.com";
        await repository.CreateAsync(ownerWaiting);
        var unverified = await CreateWithDomainAsync(verified: false);
        var verified = await CreateWithDomainAsync(verified: true);

        var ids = (await repository.GetManyWaitingForDomainAsync()).Select(b => b.Id).ToList();

        Assert.Contains(ownerWaiting.Id, ids);
        Assert.Contains(unverified.Id, ids);
        Assert.DoesNotContain(verified.Id, ids);

        async Task<PartnerBusiness> CreateWithDomainAsync(bool verified)
        {
            var organization = await organizationRepository.CreateTestOrganizationAsync();
            var domain = new OrganizationDomain
            {
                OrganizationId = organization.Id,
                DomainName = $"{Guid.NewGuid():N}.example.com",
                Txt = "jam=1",
            };
            domain.SetNextRunDate(12);
            if (verified)
            {
                domain.SetVerifiedDate();
            }
            await domainRepository.CreateAsync(domain);

            var business = CreateBusiness($"biz_{Guid.NewGuid():N}");
            business.OrganizationId = organization.Id;
            return await repository.CreateAsync(business);
        }
    }

    private static PartnerBusiness CreateBusiness(string externalId) => new()
    {
        ExternalId = externalId,
        OrganizationId = Guid.NewGuid(),
        Name = "Example Ltd",
    };
}
