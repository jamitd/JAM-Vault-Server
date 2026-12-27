using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Utilities;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Partner;

public class PartnerFamilyClaimRepositoryTests
{
    private static readonly DateTime _date = new(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    [Theory, DatabaseData]
    public async Task Claims_AreFoundByBusinessAndByVault_AndGoWithThePerson(
        IPartnerFamilyClaimRepository repository, IPartnerBusinessRepository businessRepository,
        IPartnerMemberRepository memberRepository)
    {
        var (business, member) = await CreateMemberAsync(businessRepository, memberRepository);
        var (_, otherMember) = await CreateMemberAsync(businessRepository, memberRepository);
        var claim = await repository.CreateAsync(Create(member));
        // Several claims without a vault may exist at once.
        await repository.CreateAsync(Create(otherMember));

        claim.OrganizationId = CoreHelpers.GenerateComb();
        claim.InvitationCode = null;
        claim.InvitationsSent = 2;
        claim.PersonalEmailsSent = 3;
        claim.ClaimedDate = _date.AddDays(1);
        claim.Offer = PartnerFamilyOffer.Free;
        claim.PaidUntil = _date.AddDays(2);
        claim.EndedDate = _date.AddDays(3);
        claim.RevisionDate = _date.AddDays(4);
        await repository.ReplaceAsync(claim);

        Assert.Equivalent(claim, Assert.Single(await repository.GetManyByPartnerBusinessIdAsync(business.Id)), strict: true);
        Assert.Equivalent(claim, await repository.GetByOrganizationIdAsync(claim.OrganizationId.Value), strict: true);
        Assert.Null(await repository.GetByOrganizationIdAsync(CoreHelpers.GenerateComb()));

        await memberRepository.DeleteAsync(member);
        Assert.Null(await repository.GetByIdAsync(claim.Id));
    }

    private static PartnerFamilyClaim Create(PartnerMember member) => new()
    {
        PartnerMemberId = member.Id,
        InvitationCode = Guid.NewGuid(),
        InvitationDate = _date,
        InvitationsSent = 1,
        CreationDate = _date,
        RevisionDate = _date,
    };

    private static async Task<(PartnerBusiness, PartnerMember)> CreateMemberAsync(
        IPartnerBusinessRepository businessRepository, IPartnerMemberRepository memberRepository)
    {
        var business = await businessRepository.CreateAsync(new PartnerBusiness
        {
            ExternalId = $"biz_{Guid.NewGuid():N}",
            OrganizationId = CoreHelpers.GenerateComb(),
            Name = "Example Ltd",
        });
        var member = await memberRepository.CreateAsync(new PartnerMember
        {
            PartnerBusinessId = business.Id,
            ExternalId = "stf_1",
            Name = "Alex Example",
            Email = "alex@example.com",
        });
        return (business, member);
    }
}
