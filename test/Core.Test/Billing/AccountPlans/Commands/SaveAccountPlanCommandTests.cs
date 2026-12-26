using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Platform.Push;
using Bit.Core.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

[SutProviderCustomize]
public class SaveAccountPlanCommandTests
{
    [Theory]
    [BitAutoData(AccountPlanType.Business)]
    [BitAutoData(AccountPlanType.Family)]
    [BitAutoData(AccountPlanType.Individual)]
    public async Task SaveAsync_UnknownHolder_ReturnsNotFound(
        AccountPlanType type, Guid holderId, SutProvider<SaveAccountPlanCommand> sutProvider)
    {
        var result = await sutProvider.Sut.SaveAsync(new SaveAccountPlanRequest(type, holderId, null, false));

        Assert.IsType<AccountPlanHolderNotFound>(result.AsError);
        await sutProvider.GetDependency<IAccountPlanRepository>().DidNotReceiveWithAnyArgs()
            .UpsertAsync(default!);
    }

    [Theory, BitAutoData]
    public async Task SaveAsync_NewBusiness_CreatesPlanForOrganization(
        Guid organizationId, SutProvider<SaveAccountPlanCommand> sutProvider)
    {
        sutProvider.GetDependency<IOrganizationRepository>().GetByIdAsync(organizationId)
            .Returns(new Organization { Id = organizationId });

        var result = await sutProvider.Sut.SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Business, organizationId, null, false));

        Assert.Equal(organizationId, result.AsSuccess.OrganizationId);
        Assert.Null(result.AsSuccess.UserId);
        Assert.Null(result.AsSuccess.SuspendedDate);
        await sutProvider.GetDependency<IAccountPlanRepository>().Received(1).UpsertAsync(result.AsSuccess);
    }

    [Theory, BitAutoData]
    public async Task SaveAsync_AlreadySuspended_KeepsFirstDateUntilResumed(
        Guid organizationId, DateTime suspendedDate, SutProvider<SaveAccountPlanCommand> sutProvider)
    {
        var plan = new AccountPlan
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            SuspendedDate = suspendedDate,
        };
        sutProvider.GetDependency<IOrganizationRepository>().GetByIdAsync(organizationId)
            .Returns(new Organization { Id = organizationId });
        sutProvider.GetDependency<IAccountPlanRepository>().GetByOrganizationIdAsync(organizationId).Returns(plan);

        await sutProvider.Sut.SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Business, organizationId, null, true));
        Assert.Equal(suspendedDate, plan.SuspendedDate);

        await sutProvider.Sut.SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Business, organizationId, null, false));
        Assert.Null(plan.SuspendedDate);
    }

    [Theory, BitAutoData]
    public async Task SaveAsync_Individual_SavesPlanThenGrantsPremium(
        Guid userId, DateTime validUntil, SutProvider<SaveAccountPlanCommand> sutProvider)
    {
        var user = new User { Id = userId, Premium = false };
        sutProvider.GetDependency<IUserRepository>().GetByIdAsync(userId).Returns(user);

        var result = await sutProvider.Sut.SaveAsync(
            new SaveAccountPlanRequest(AccountPlanType.Individual, userId, validUntil, false));

        Assert.Equal(userId, result.AsSuccess.UserId);
        Assert.Equal(validUntil, result.AsSuccess.ValidUntil);
        Assert.True(user.Premium);
        Assert.Equal((short)1, user.MaxStorageGb);
        Received.InOrder(() =>
        {
            sutProvider.GetDependency<IAccountPlanRepository>().UpsertAsync(result.AsSuccess);
            sutProvider.GetDependency<IUserRepository>().ReplaceAsync(user);
        });
        Assert.Single(sutProvider.GetDependency<IPushNotificationService>().ReceivedCalls());
    }
}
