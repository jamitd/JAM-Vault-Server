using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Utilities;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Partner;

public class PartnerDomainConfirmationRepositoryTests
{
    [Theory, DatabaseData]
    public async Task GetMany_ReturnsOnlyThisBusinessOldestFirst(
        IPartnerDomainConfirmationRepository repository, IPartnerBusinessRepository businessRepository)
    {
        var business = await CreateBusinessAsync(businessRepository);
        var other = await CreateBusinessAsync(businessRepository);
        var now = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        await repository.CreateAsync(Create(business, "second.example", now.AddMinutes(1)));
        await repository.CreateAsync(Create(business, "first.example", now));
        await repository.CreateAsync(Create(other, "other.example", now));

        var actual = await repository.GetManyByPartnerBusinessIdAsync(business.Id);

        Assert.Equal(["first.example", "second.example"], actual.Select(c => c.DomainName));
        Assert.All(actual, c => Assert.Equal("staff@jam.example", c.ConfirmedBy));
        Assert.Equal(now, actual.First().CreationDate);

        await businessRepository.DeleteAsync(business);
        Assert.Empty(await repository.GetManyByPartnerBusinessIdAsync(business.Id));
        await businessRepository.DeleteAsync(other);
    }

    private static PartnerDomainConfirmation Create(PartnerBusiness business, string domain, DateTime now) => new()
    {
        PartnerBusinessId = business.Id,
        DomainName = domain,
        ConfirmedBy = "staff@jam.example",
        CreationDate = now,
    };

    private static Task<PartnerBusiness> CreateBusinessAsync(IPartnerBusinessRepository repository) =>
        repository.CreateAsync(new PartnerBusiness
        {
            ExternalId = $"biz_{Guid.NewGuid():N}",
            OrganizationId = CoreHelpers.GenerateComb(),
            Name = "Example",
        });
}
