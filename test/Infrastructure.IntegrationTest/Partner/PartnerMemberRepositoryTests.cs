using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Utilities;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Partner;

public class PartnerMemberRepositoryTests
{
    private static readonly DateTime _now = new(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    [Theory, DatabaseData]
    public async Task CreateReplaceAndDelete_RoundTrips(
        IPartnerMemberRepository repository, IPartnerBusinessRepository businessRepository)
    {
        var business = await CreateBusinessAsync(businessRepository);
        var member = await repository.CreateAsync(CreateMember(business, "stf_1"));
        var sharedVault = new PartnerMemberSharedVault(Guid.NewGuid(), true);

        member.Revision = 3;
        member.RequestHash = "hash";
        member.Type = PartnerMemberType.Student;
        member.Name = "Zoë O'Brien";
        member.Email = "zoe@example.com";
        member.WorkVault = true;
        member.Role = OrganizationUserType.Admin;
        member.RoleApproved = true;
        member.Status = PartnerMemberStatus.Left;
        member.LeavesAt = _now;
        member.SetSharedVaults([sharedVault]);
        member.OrganizationUserId = Guid.NewGuid();
        member.NewEmail = "new@example.com";
        member.NewEmailRequestedDate = _now.AddDays(1);
        member.NewEmailConfirmedDate = _now.AddDays(2);
        member.LockedDate = _now.AddDays(3);
        member.RemovalDate = _now.AddDays(4);
        member.SetPending(PartnerPendingChange.Email, PartnerPendingReason.AdminOrOwner, _now);
        member.PendingRole = OrganizationUserType.Owner;
        member.PendingEmail = "pending@example.com";
        member.PendingLeavesAt = _now.AddDays(5);
        member.PendingNotified = true;
        member.NotifiedState = "state";
        member.LeavingEmailsOff = true;
        member.LeavingEmailDays = 30;
        member.LeavingEmailLeavesAt = _now.AddDays(3);
        await repository.ReplaceAsync(member);

        var actual = await repository.GetByExternalIdAsync(business.Id, "stf_1");
        Assert.Equivalent(member, actual, strict: true);
        Assert.Equal([sharedVault], actual!.GetSharedVaults());

        await repository.DeleteAsync(actual);
        Assert.Null(await repository.GetByIdAsync(member.Id));
        await businessRepository.DeleteAsync(business);
    }

    [Theory, DatabaseData]
    public async Task Get_KeepsBusinessesAndCaseApart(
        IPartnerMemberRepository repository, IPartnerBusinessRepository businessRepository)
    {
        var business = await CreateBusinessAsync(businessRepository);
        var other = await CreateBusinessAsync(businessRepository);
        await repository.CreateAsync(CreateMember(business, "stf_1"));
        await repository.CreateAsync(CreateMember(business, "STF_1"));
        var elsewhere = await repository.CreateAsync(CreateMember(other, "stf_1"));

        var members = await repository.GetManyByPartnerBusinessIdAsync(business.Id);

        Assert.Equal(["STF_1", "stf_1"], members.Select(m => m.ExternalId).Order(StringComparer.Ordinal));
        Assert.Equal(elsewhere.Id, (await repository.GetByExternalIdAsync(other.Id, "stf_1"))!.Id);
        Assert.Null(await repository.GetByExternalIdAsync(other.Id, "STF_1"));
        await Assert.ThrowsAnyAsync<Exception>(() => repository.CreateAsync(CreateMember(other, "stf_1")));

        await businessRepository.DeleteAsync(business);
        Assert.Empty(await repository.GetManyByPartnerBusinessIdAsync(business.Id));
        await businessRepository.DeleteAsync(other);
    }

    private static PartnerMember CreateMember(PartnerBusiness business, string externalId) => new()
    {
        PartnerBusinessId = business.Id,
        ExternalId = externalId,
        Name = "Sam",
        Email = "sam@example.com",
        CreationDate = _now,
        RevisionDate = _now,
    };

    private static Task<PartnerBusiness> CreateBusinessAsync(IPartnerBusinessRepository repository) =>
        repository.CreateAsync(new PartnerBusiness
        {
            ExternalId = $"biz_{Guid.NewGuid():N}",
            OrganizationId = CoreHelpers.GenerateComb(),
            Name = "Example",
        });
}
