using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Utilities;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Partner;

public class PartnerManualApprovalRepositoryTests
{
    [Theory, DatabaseData]
    public async Task ItRemembersTheApprovalAndThenOnlyItsOutcome(
        IPartnerManualApprovalRepository repository, IPartnerBusinessRepository businessRepository)
    {
        var business = await CreateBusinessAsync(businessRepository);
        var other = await CreateBusinessAsync(businessRepository);
        var now = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var second = Create(business, "second", now.AddMinutes(1));
        await repository.CreateAsync(second);
        await repository.CreateAsync(Create(business, "first", now));
        await repository.CreateAsync(Create(other, "other", now));

        second.ProcessedDate = now.AddMinutes(2);
        second.Problem = "It changed.";
        second.ApprovedBy = "someone-else@jam.example";
        await repository.UpdateOutcomeAsync(second);

        var actual = (await repository.GetManyByPartnerBusinessIdAsync(business.Id)).ToList();
        Assert.Equal(["first", "second"], actual.Select(a => a.RequestId));
        Assert.Null(actual[0].ProcessedDate);
        Assert.Null(actual[0].Problem);
        Assert.Equal(now, actual[0].CreationDate);
        Assert.Equal(now.AddMinutes(2), actual[1].ProcessedDate);
        Assert.Equal("It changed.", actual[1].Problem);
        Assert.All(actual, a =>
        {
            Assert.Equal("staff@jam.example", a.ApprovedBy);
            Assert.Equal("Add a domain.", a.Description);
            Assert.Equal("Phoned the head teacher.", a.Reason);
            Assert.Equal("version", a.RequestVersion);
        });

        await businessRepository.DeleteAsync(business);
        Assert.Empty(await repository.GetManyByPartnerBusinessIdAsync(business.Id));
        await businessRepository.DeleteAsync(other);
    }

    private static PartnerManualApproval Create(PartnerBusiness business, string requestId, DateTime now) => new()
    {
        PartnerBusinessId = business.Id,
        RequestId = requestId,
        RequestVersion = "version",
        Description = "Add a domain.",
        Reason = "Phoned the head teacher.",
        ApprovedBy = "staff@jam.example",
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
