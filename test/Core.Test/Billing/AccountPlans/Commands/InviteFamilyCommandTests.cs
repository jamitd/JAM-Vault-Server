using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations;
using Bit.Core.Billing.AccountPlans;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.Enums;
using Bit.Core.Entities;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

[SutProviderCustomize]
public class InviteFamilyCommandTests
{
    private const string _email = "alex@example.com";
    private static readonly AccountPlanTerms _terms = new(null, null);

    [Theory]
    [BitAutoData("", 6, typeof(InvalidFamilyName))]
    [BitAutoData("Reed", 5, typeof(InvalidFamilySize))]
    [BitAutoData("Reed", 11, typeof(InvalidFamilySize))]
    public async Task InviteAsync_InvalidDetails_InvitesNobody(
        string name, int members, Type error, SutProvider<InviteFamilyCommand> sutProvider)
    {
        var result = await sutProvider.Sut.InviteAsync(name, _email, members, _terms);

        Assert.IsType(error, result.AsError);
        await AssertNobodyInvitedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task InviteAsync_WorkAccount_InvitesNobody(User user, SutProvider<InviteFamilyCommand> sutProvider)
    {
        sutProvider.GetDependency<IUserRepository>().GetByEmailAsync(_email).Returns(user);
        sutProvider.GetDependency<IUserService>().IsClaimedByAnyOrganizationAsync(user.Id).Returns(true);

        var result = await sutProvider.Sut.InviteAsync("Reed", _email, 6, _terms);

        Assert.IsType<WorkAccount>(result.AsError);
        await AssertNobodyInvitedAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task InviteAsync_InvitesOnlyTheOwner_AndMakesNoKeys(
        AccountPlan plan, SutProvider<InviteFamilyCommand> sutProvider)
    {
        sutProvider.GetDependency<IUserRepository>().GetByEmailAsync(_email).ReturnsNull();
        Organization? created = null;
        sutProvider.GetDependency<IResellerClientOrganizationSignUpCommand>()
            .SignUpResellerClientAsync(Arg.Do<Organization>(o => created = o), _email)
            .Returns(c => new ResellerClientOrganizationSignUpResponse(c.Arg<Organization>(), new OrganizationUser()));
        sutProvider.GetDependency<ISaveAccountPlanCommand>().SaveAsync(Arg.Any<SaveAccountPlanRequest>())
            .Returns(plan);

        var result = await sutProvider.Sut.InviteAsync(" Reed <b> ", " Alex@Example.com ", 8, _terms);

        Assert.True(result.IsSuccess);
        Assert.NotNull(created);
        Assert.Equal("Reed &lt;b&gt;", created.Name);
        Assert.Equal(PlanType.FamiliesAnnually, created.PlanType);
        Assert.Equal(8, created.Seats);
        Assert.Null(created.PublicKey);
        Assert.Null(created.PrivateKey);
        await sutProvider.GetDependency<ISaveAccountPlanCommand>().Received(1)
            .SaveAsync(new SaveAccountPlanRequest(AccountPlanType.Family, created.Id, null, false));
    }

    private static Task AssertNobodyInvitedAsync(SutProvider<InviteFamilyCommand> sutProvider) =>
        sutProvider.GetDependency<IResellerClientOrganizationSignUpCommand>().DidNotReceiveWithAnyArgs()
            .SignUpResellerClientAsync(default!, default!);
}
