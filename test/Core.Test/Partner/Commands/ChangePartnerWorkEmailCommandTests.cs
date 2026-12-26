using Bit.Core.Entities;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Tokens;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Partner.Commands;

[SutProviderCustomize]
public class ChangePartnerWorkEmailCommandTests
{
    private const string _token = "token";

    [Theory, BitAutoData]
    public async Task AgreeAsync_RecordsItAndSendsTheCode(SutProvider<ChangePartnerWorkEmailCommand> sutProvider)
    {
        var (member, user) = SetUp(sutProvider);

        var result = await sutProvider.Sut.AgreeAsync(_token);

        Assert.True(result.IsSuccess);
        Assert.NotNull(member.NewEmailConfirmedDate);
        await sutProvider.GetDependency<IPartnerMemberRepository>().Received(1).ReplaceAsync(member);
        await sutProvider.GetDependency<IUserService>().Received(1).InitiateEmailChangeAsync(user, "new@example.com");
    }

    [Theory, BitAutoData]
    public async Task AgreeAsync_WhenTheRequestChangedOrThePersonIsGone_IsRefused(
        SutProvider<ChangePartnerWorkEmailCommand> sutProvider)
    {
        var (member, user) = SetUp(sutProvider);

        user.Email = "moved@example.com";
        await AssertRefusedAsync();
        user.Email = "old@example.com";

        var newEmail = member.NewEmail;
        member.NewEmail = "another@example.com";
        await AssertRefusedAsync();
        member.NewEmail = newEmail;

        sutProvider.GetDependency<IOrganizationUserRepository>().GetByIdAsync(member.OrganizationUserId!.Value)
            .Returns((OrganizationUser?)null);
        await AssertRefusedAsync();

        await sutProvider.GetDependency<IUserService>().DidNotReceiveWithAnyArgs().InitiateEmailChangeAsync(default!, default!);

        async Task AssertRefusedAsync() =>
            Assert.IsType<PartnerLinkExpired>((await sutProvider.Sut.AgreeAsync(_token)).AsError);
    }

    [Theory, BitAutoData]
    public async Task NeedsAgreementAsync_OnlyForThePortalsPeople_UntilTheyAgreeToThatAddress(
        SutProvider<ChangePartnerWorkEmailCommand> sutProvider, User stranger)
    {
        var (member, user) = SetUp(sutProvider);
        sutProvider.GetDependency<IOrganizationUserRepository>().GetManyByUserAsync(stranger.Id).Returns([]);

        Assert.False(await sutProvider.Sut.NeedsAgreementAsync(stranger, "new@example.com"));
        Assert.True(await sutProvider.Sut.NeedsAgreementAsync(user, "new@example.com"));

        member.NewEmailConfirmedDate = DateTime.UtcNow;
        Assert.False(await sutProvider.Sut.NeedsAgreementAsync(user, "NEW@example.com"));
        Assert.True(await sutProvider.Sut.NeedsAgreementAsync(user, "other@example.com"));
    }

    private static (PartnerMember Member, User User) SetUp(SutProvider<ChangePartnerWorkEmailCommand> sutProvider)
    {
        sutProvider.SetDependency(new PartnerBusinessLock());
        sutProvider.SetDependency(TimeProvider.System);
        sutProvider.Create();

        var user = new User { Id = Guid.NewGuid(), Email = "old@example.com" };
        var organizationUser = new OrganizationUser
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            UserId = user.Id,
        };
        var business = new PartnerBusiness { Id = Guid.NewGuid(), ExternalId = "cus_1", Name = "Business" };
        var member = new PartnerMember
        {
            Id = Guid.NewGuid(),
            PartnerBusinessId = business.Id,
            OrganizationUserId = organizationUser.Id,
            Email = user.Email,
            NewEmail = "new@example.com",
            NewEmailRequestedDate = DateTime.UtcNow,
        };
        var tokenable = new PartnerEmailChangeTokenable(member, DateTime.UtcNow);
        sutProvider.GetDependency<IDataProtectorTokenFactory<PartnerEmailChangeTokenable>>()
            .TryUnprotect(_token, out Arg.Any<PartnerEmailChangeTokenable>()!)
            .Returns(call =>
            {
                call[1] = tokenable;
                return true;
            });
        sutProvider.GetDependency<IPartnerMemberRepository>().GetByIdAsync(member.Id).Returns(member);
        sutProvider.GetDependency<IPartnerMemberRepository>().GetManyByPartnerBusinessIdAsync(business.Id).Returns([member]);
        sutProvider.GetDependency<IPartnerBusinessRepository>().GetByIdAsync(business.Id).Returns(business);
        sutProvider.GetDependency<IPartnerBusinessRepository>()
            .GetByOrganizationIdAsync(organizationUser.OrganizationId).Returns(business);
        sutProvider.GetDependency<IOrganizationUserRepository>().GetByIdAsync(organizationUser.Id).Returns(organizationUser);
        sutProvider.GetDependency<IOrganizationUserRepository>().GetManyByUserAsync(user.Id).Returns([organizationUser]);
        sutProvider.GetDependency<IUserRepository>().GetByIdAsync(user.Id).Returns(user);
        return (member, user);
    }
}
