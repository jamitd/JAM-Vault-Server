using Bit.Core.Auth.Enums;
using Bit.Core.Auth.Models.Business.Tokenables;
using Bit.Core.Billing.AccountPlans;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Mail;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Platform.Mail.Mailer;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Tokens;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

[SutProviderCustomize]
public class InviteIndividualCommandTests
{
    private const string _email = "sam@example.com";
    private static readonly AccountPlanTerms _terms = new(new DateTime(2028, 1, 1), new AccountPlanDiscountTerms(
        25, AccountPlanDiscountDuration.EveryPayment, AccountPlanDiscountSource.Admin, "Left a business"));

    [Theory, BitAutoData]
    public async Task InviteAsync_NewPerson_EmailsLinkThatOnlyTheyReceive(
        SutProvider<InviteIndividualCommand> sutProvider)
    {
        SetUp(sutProvider, user: null);
        RegistrationEmailVerificationTokenable? tokenable = null;
        sutProvider.GetDependency<IDataProtectorTokenFactory<RegistrationEmailVerificationTokenable>>()
            .Protect(Arg.Do<RegistrationEmailVerificationTokenable>(t => tokenable = t)).Returns("the-token");

        var result = await sutProvider.Sut.InviteAsync(" Sam@Example.com ", _terms);

        Assert.NotNull(result.AsSuccess.InvitationId);
        Assert.Null(result.AsSuccess.UserId);
        await sutProvider.GetDependency<IAccountInvitationRepository>().Received(1).CreateAsync(
            Arg.Is<AccountInvitation>(i => i.Email == _email && i.ValidUntil == _terms.ValidUntil &&
                i.PercentOff == 25 && i.DiscountDuration == AccountPlanDiscountDuration.EveryPayment));
        Assert.NotNull(tokenable);
        Assert.Equal(_email, tokenable.Email);
        Assert.Equal(RegistrationSource.AccountInvitation, tokenable.RegistrationSource);
        await sutProvider.GetDependency<IMailer>().Received(1).SendEmail(
            Arg.Is<BaseMail<AccountInvitationView>>(m => m.ToEmails.Single() == _email && m.View.Token == "the-token"));
    }

    [Theory, BitAutoData]
    public async Task InviteAsync_AlreadyInvited_SendsNothing(
        AccountInvitation existing, SutProvider<InviteIndividualCommand> sutProvider)
    {
        SetUp(sutProvider, user: null);
        sutProvider.GetDependency<IAccountInvitationRepository>().GetByEmailAsync(_email).Returns(existing);

        var result = await sutProvider.Sut.InviteAsync(_email, _terms);

        Assert.IsType<AlreadyInvited>(result.AsError);
        await AssertNoEmailAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task InviteAsync_ExistingAccount_GivesPlanWithoutEmail(
        User user, AccountPlan plan, SutProvider<InviteIndividualCommand> sutProvider)
    {
        SetUp(sutProvider, user);
        sutProvider.GetDependency<ISaveAccountPlanCommand>()
            .SaveAsync(new SaveAccountPlanRequest(AccountPlanType.Individual, user.Id, _terms.ValidUntil, false))
            .Returns(plan);

        var result = await sutProvider.Sut.InviteAsync(_email, _terms);

        Assert.Equal(new InviteIndividualResult(null, user.Id), result.AsSuccess);
        await sutProvider.GetDependency<ISetAccountPlanDiscountCommand>().Received(1).SetAsync(plan, _terms.Discount);
        await AssertNoEmailAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task InviteAsync_WorkAccountOrExistingPlan_IsRefused(
        User user, AccountPlan plan, SutProvider<InviteIndividualCommand> sutProvider)
    {
        SetUp(sutProvider, user);
        sutProvider.GetDependency<IUserService>().IsClaimedByAnyOrganizationAsync(user.Id).Returns(true);
        Assert.IsType<WorkAccount>((await sutProvider.Sut.InviteAsync(_email, _terms)).AsError);

        sutProvider.GetDependency<IAccountPlanRepository>().GetByUserIdAsync(user.Id).Returns(plan);
        Assert.IsType<AlreadyHasPlan>((await sutProvider.Sut.InviteAsync(_email, _terms)).AsError);

        await sutProvider.GetDependency<ISaveAccountPlanCommand>().DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Theory, BitAutoData]
    public async Task ResendAsync_AccountCreatedMeanwhile_GivesPlan(
        User user, AccountInvitation invitation, SutProvider<InviteIndividualCommand> sutProvider)
    {
        invitation.Email = _email;
        SetUp(sutProvider, user);

        var result = await sutProvider.Sut.ResendAsync(invitation);

        Assert.Equal(user.Id, result.AsSuccess.UserId);
        await sutProvider.GetDependency<IAcceptAccountInvitationCommand>().Received(1).AcceptAsync(user);
        await AssertNoEmailAsync(sutProvider);
    }

    [Theory, BitAutoData]
    public async Task ResendAsync_StillWaiting_SendsAgain(
        AccountInvitation invitation, SutProvider<InviteIndividualCommand> sutProvider)
    {
        invitation.Email = _email;
        SetUp(sutProvider, user: null);

        var result = await sutProvider.Sut.ResendAsync(invitation);

        Assert.Equal(invitation.Id, result.AsSuccess.InvitationId);
        await sutProvider.GetDependency<IAccountInvitationRepository>().Received(1).ReplaceAsync(invitation);
        await sutProvider.GetDependency<IMailer>().Received(1).SendEmail(Arg.Any<BaseMail<AccountInvitationView>>());
    }

    private static void SetUp(SutProvider<InviteIndividualCommand> sutProvider, User? user)
    {
        sutProvider.GetDependency<IUserRepository>().GetByEmailAsync(_email).Returns(user);
        sutProvider.GetDependency<IAccountPlanRepository>().GetByUserIdAsync(Arg.Any<Guid>()).ReturnsNull();
        var invitations = sutProvider.GetDependency<IAccountInvitationRepository>();
        invitations.GetByEmailAsync(_email).ReturnsNull();
        invitations.CreateAsync(Arg.Any<AccountInvitation>()).Returns(c => c.Arg<AccountInvitation>());
    }

    private static Task AssertNoEmailAsync(SutProvider<InviteIndividualCommand> sutProvider) =>
        sutProvider.GetDependency<IMailer>().DidNotReceiveWithAnyArgs()
            .SendEmail(Arg.Any<BaseMail<AccountInvitationView>>());
}
