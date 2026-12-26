using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Partner;

public class PartnerEventRepositoryTests
{
    [Theory, DatabaseData]
    public async Task GetManyDue_ReturnsTheOldestThatAreDue(IPartnerEventRepository repository)
    {
        // Far in the past, so that events from other tests come later.
        var now = new DateTime(2001, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var second = await repository.CreateAsync(Create("stf_1", now));
        var first = await repository.CreateAsync(Create(null, now.AddMinutes(-1)));
        var later = await repository.CreateAsync(Create("stf_2", now.AddMinutes(1)));

        Assert.Equal([first.Id, second.Id], (await repository.GetManyDueAsync(now, 10)).Select(e => e.Id));
        Assert.Equal([first.Id], (await repository.GetManyDueAsync(now, 1)).Select(e => e.Id));

        first.Attempts = 1;
        first.NextAttemptDate = now.AddHours(1);
        await repository.ReplaceAsync(first);
        Assert.Equivalent(second, Assert.Single(await repository.GetManyDueAsync(now, 10)), strict: true);
        Assert.Equal(1, (await repository.GetByIdAsync(first.Id))!.Attempts);

        foreach (var partnerEvent in new[] { first, second, later })
        {
            await repository.DeleteAsync(partnerEvent);
        }

        Assert.Empty(await repository.GetManyDueAsync(now.AddDays(1), 10));
    }

    private static PartnerEvent Create(string? memberId, DateTime due) => new()
    {
        BusinessExternalId = "biz_1",
        MemberExternalId = memberId,
        NextAttemptDate = due,
        CreationDate = due,
    };
}
