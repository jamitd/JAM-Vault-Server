using Bit.Core.AdminConsole.Entities;
using Bit.Core.Billing.AccountPlans;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Models.Data.Organizations.OrganizationUsers;
using Bit.Core.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Commands;

[SutProviderCustomize]
public class ChangeOrganizationPlanCommandTests
{
    [Theory]
    [BitAutoData(AccountPlanType.Family, 5, typeof(InvalidFamilySize))]
    [BitAutoData(AccountPlanType.Family, 11, typeof(InvalidFamilySize))]
    [BitAutoData(AccountPlanType.Business, 0, typeof(InvalidPlaces))]
    [BitAutoData(AccountPlanType.Business, 100_001, typeof(InvalidPlaces))]
    [BitAutoData(AccountPlanType.Business, 3, typeof(TooManyMembers))]
    public async Task ChangeAsync_InvalidPlaces_ChangesNothing(
        AccountPlanType type, int seats, Type error, SutProvider<ChangeOrganizationPlanCommand> sutProvider)
    {
        var organization = SetUp(sutProvider, seats: 20, occupied: 4);

        var result = await sutProvider.Sut.ChangeAsync(organization, type, seats, null);

        Assert.IsType(error, result.AsError);
        Assert.Equal(20, organization.Seats);
        await sutProvider.GetDependency<IOrganizationRepository>().DidNotReceiveWithAnyArgs().ReplaceAsync(default!);
        await sutProvider.GetDependency<ISaveAccountPlanCommand>().DidNotReceiveWithAnyArgs().SaveAsync(default!);
    }

    [Theory]
    [BitAutoData(true)]
    [BitAutoData(false)]
    public async Task ChangeAsync_SetsPlaces_AndKeepsSuspension(
        bool suspended, SutProvider<ChangeOrganizationPlanCommand> sutProvider)
    {
        var organization = SetUp(sutProvider, seats: 20, occupied: 4);
        sutProvider.GetDependency<IAccountPlanRepository>().GetByOrganizationIdAsync(organization.Id)
            .Returns(new AccountPlan { SuspendedDate = suspended ? new DateTime(2027, 1, 1) : null });

        var result = await sutProvider.Sut.ChangeAsync(organization, AccountPlanType.Family, 7, null);

        Assert.True(result.IsSuccess);
        await sutProvider.GetDependency<IOrganizationRepository>().Received(1)
            .ReplaceAsync(Arg.Is<Organization>(o => o.Seats == 7));
        await sutProvider.GetDependency<ISaveAccountPlanCommand>().Received(1)
            .SaveAsync(new SaveAccountPlanRequest(AccountPlanType.Family, organization.Id, null, suspended));
    }

    private static Organization SetUp(
        SutProvider<ChangeOrganizationPlanCommand> sutProvider, int seats, int occupied)
    {
        var organization = new Organization { Id = Guid.NewGuid(), Seats = seats };
        sutProvider.GetDependency<IOrganizationRepository>()
            .GetOccupiedSeatCountByOrganizationIdAsync(organization.Id)
            .Returns(new OrganizationSeatCounts { Users = occupied, Sponsored = 0 });
        sutProvider.GetDependency<IAccountPlanRepository>().GetByOrganizationIdAsync(organization.Id).ReturnsNull();
        sutProvider.GetDependency<ISaveAccountPlanCommand>().SaveAsync(Arg.Any<SaveAccountPlanRequest>())
            .Returns(new AccountPlan());
        return organization;
    }
}
