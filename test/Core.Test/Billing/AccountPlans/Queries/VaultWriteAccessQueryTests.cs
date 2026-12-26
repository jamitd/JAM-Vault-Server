using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Queries;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Test.Common.AutoFixture;
using Bit.Test.Common.AutoFixture.Attributes;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Xunit;

namespace Bit.Core.Test.Billing.AccountPlans.Queries;

public class VaultWriteAccessQueryTests
{
    private static readonly DateTimeOffset _now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory, BitAutoData]
    public async Task GetByUserIdAsync_NoPlansOrOrganizations_IsUnrestricted(Guid userId)
    {
        var access = await CreateSutProvider(userId).Sut.GetByUserIdAsync(userId);

        Assert.False(access.PersonalVaultIsViewOnly);
        Assert.Empty(access.ViewOnlyOrganizationIds);
    }

    [Theory, BitAutoData]
    public async Task GetByUserIdAsync_OrganizationWithoutPlan_IsUnrestricted(Guid userId, Guid organizationId)
    {
        var sutProvider = CreateSutProvider(userId, new AccountPlanSource { OrganizationId = organizationId });

        var access = await sutProvider.Sut.GetByUserIdAsync(userId);

        Assert.False(access.PersonalVaultIsViewOnly);
        Assert.Contains(organizationId, access.WritableOrganizationIds);
    }

    [Theory, BitAutoData]
    public async Task GetByUserIdAsync_OnlyViewOnlySources_RestrictsPersonalVault(Guid userId, Guid organizationId)
    {
        var sutProvider = CreateSutProvider(userId, Suspended(null), Suspended(organizationId));

        var access = await sutProvider.Sut.GetByUserIdAsync(userId);

        Assert.True(access.PersonalVaultIsViewOnly);
        Assert.Equal([organizationId], access.ViewOnlyOrganizationIds);
    }

    [Theory, BitAutoData]
    public async Task GetByUserIdAsync_OneActiveSource_KeepsPersonalVaultWritable(
        Guid userId, Guid suspendedOrganizationId, Guid activeOrganizationId)
    {
        var sutProvider = CreateSutProvider(
            userId, Suspended(suspendedOrganizationId), Active(activeOrganizationId));

        var access = await sutProvider.Sut.GetByUserIdAsync(userId);

        Assert.False(access.PersonalVaultIsViewOnly);
        Assert.Equal([suspendedOrganizationId], access.ViewOnlyOrganizationIds);
        Assert.Equal([activeOrganizationId], access.WritableOrganizationIds);
    }

    [Theory, BitAutoData]
    public async Task IsOrganizationViewOnlyAsync_FollowsThePlan(Guid userId, Guid organizationId)
    {
        var sutProvider = CreateSutProvider(userId);
        Assert.False(await sutProvider.Sut.IsOrganizationViewOnlyAsync(organizationId));

        sutProvider.GetDependency<IAccountPlanRepository>().GetByOrganizationIdAsync(organizationId)
            .Returns(new AccountPlan { SuspendedDate = _now.UtcDateTime });
        Assert.True(await sutProvider.Sut.IsOrganizationViewOnlyAsync(organizationId));
    }

    private static AccountPlanSource Suspended(Guid? organizationId) => new()
    {
        OrganizationId = organizationId,
        PlanId = Guid.NewGuid(),
        Type = AccountPlanType.Business,
        SuspendedDate = _now.UtcDateTime,
    };

    private static AccountPlanSource Active(Guid? organizationId) => new()
    {
        OrganizationId = organizationId,
        PlanId = Guid.NewGuid(),
        Type = AccountPlanType.Business,
    };

    private static SutProvider<VaultWriteAccessQuery> CreateSutProvider(
        Guid userId, params AccountPlanSource[] sources)
    {
        var sutProvider = new SutProvider<VaultWriteAccessQuery>()
            .SetDependency<TimeProvider>(new FakeTimeProvider(_now))
            .Create();
        sutProvider.GetDependency<IAccountPlanRepository>().GetManySourcesByUserIdAsync(userId).Returns(sources);
        return sutProvider;
    }
}
