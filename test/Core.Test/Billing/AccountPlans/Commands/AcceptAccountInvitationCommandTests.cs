using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

[SutProviderCustomize]
public class AcceptAccountInvitationCommandTests
{
    [Theory, BitAutoData]
    public async Task AcceptAsync_NoInvitation_DoesNothing(
        User user, SutProvider<AcceptAccountInvitationCommand> sutProvider)
    {
        sutProvider.GetDependency<IAccountInvitationRepository>().GetByEmailAsync(Arg.Any<string>()).ReturnsNull();

        await sutProvider.Sut.AcceptAsync(user);

        await sutProvider.GetDependency<ISaveAccountPlanCommand>().DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Theory]
    [BitAutoData(true)]
    [BitAutoData(false)]
    public async Task AcceptAsync_GivesPromisedPlan_ThenDeletesInvitation(
        bool hasDiscount, User user, AccountInvitation invitation, AccountPlan plan,
        SutProvider<AcceptAccountInvitationCommand> sutProvider)
    {
        user.Email = "Sam@Example.com";
        invitation.PercentOff = hasDiscount ? 25 : null;
        sutProvider.GetDependency<IAccountInvitationRepository>().GetByEmailAsync("sam@example.com").Returns(invitation);
        sutProvider.GetDependency<ISaveAccountPlanCommand>()
            .SaveAsync(new SaveAccountPlanRequest(AccountPlanType.Individual, user.Id, invitation.ValidUntil, false))
            .Returns(plan);

        await sutProvider.Sut.AcceptAsync(user);

        await sutProvider.GetDependency<ISetAccountPlanDiscountCommand>().Received(hasDiscount ? 1 : 0)
            .SetAsync(plan, Arg.Is<AccountPlanDiscountTerms>(t => t.PercentOff == 25));
        await sutProvider.GetDependency<IAccountInvitationRepository>().Received(1).DeleteAsync(invitation);
    }

    [Theory, BitAutoData]
    public async Task AcceptAsync_PlanNotSaved_KeepsInvitation(
        User user, AccountInvitation invitation, SutProvider<AcceptAccountInvitationCommand> sutProvider)
    {
        sutProvider.GetDependency<IAccountInvitationRepository>().GetByEmailAsync(Arg.Any<string>())
            .Returns(invitation);
        sutProvider.GetDependency<ISaveAccountPlanCommand>().SaveAsync(Arg.Any<SaveAccountPlanRequest>())
            .Returns(new AccountPlanHolderNotFound());

        await sutProvider.Sut.AcceptAsync(user);

        await sutProvider.GetDependency<IAccountInvitationRepository>().DidNotReceiveWithAnyArgs()
            .DeleteAsync(default!);
    }
}
