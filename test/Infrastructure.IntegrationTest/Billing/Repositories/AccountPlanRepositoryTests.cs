using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Repositories;
using Bit.Infrastructure.IntegrationTest.AdminConsole;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Billing.Repositories;

public class AccountPlanRepositoryTests
{
    private static readonly DateTime _validUntil = new(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    [Theory, DatabaseData]
    public async Task CreateReadAndReplace_RoundTrips(
        IAccountPlanRepository accountPlanRepository,
        IOrganizationRepository organizationRepository,
        IUserRepository userRepository)
    {
        var organization = await organizationRepository.CreateTestOrganizationAsync();
        var user = await userRepository.CreateTestUserAsync();
        var family = await accountPlanRepository.CreateAsync(new AccountPlan
        {
            OrganizationId = organization.Id,
            Type = AccountPlanType.Family,
            ValidUntil = _validUntil,
        });
        var individual = await accountPlanRepository.CreateAsync(new AccountPlan
        {
            UserId = user.Id,
            Type = AccountPlanType.Individual,
        });

        family.SuspendedDate = _validUntil;
        family.ValidUntil = null;
        await accountPlanRepository.ReplaceAsync(family);

        var actualFamily = await accountPlanRepository.GetByOrganizationIdAsync(organization.Id);
        Assert.NotNull(actualFamily);
        Assert.Equal(family.Id, actualFamily.Id);
        Assert.Equal(AccountPlanType.Family, actualFamily.Type);
        Assert.Null(actualFamily.UserId);
        Assert.Null(actualFamily.ValidUntil);
        Assert.Equal(_validUntil, actualFamily.SuspendedDate);

        var actualIndividual = await accountPlanRepository.GetByUserIdAsync(user.Id);
        Assert.Equal(individual.Id, actualIndividual?.Id);
        Assert.Null(await accountPlanRepository.GetByUserIdAsync(organization.Id));
    }

    [Theory, DatabaseData]
    public async Task CreateAsync_SecondPlanForSameHolder_Throws(
        IAccountPlanRepository accountPlanRepository, IUserRepository userRepository)
    {
        var user = await userRepository.CreateTestUserAsync();
        await accountPlanRepository.CreateAsync(new AccountPlan { UserId = user.Id });

        await Assert.ThrowsAnyAsync<Exception>(
            () => accountPlanRepository.CreateAsync(new AccountPlan { UserId = user.Id }));
    }

    [Theory, DatabaseData]
    public async Task GetManySourcesByUserIdAsync_ReturnsOwnPlanAndConfirmedEnabledOrganizations(
        IAccountPlanRepository accountPlanRepository,
        IOrganizationRepository organizationRepository,
        IOrganizationUserRepository organizationUserRepository,
        IUserRepository userRepository)
    {
        var user = await userRepository.CreateTestUserAsync();
        var withPlan = await organizationRepository.CreateTestOrganizationAsync();
        var withoutPlan = await organizationRepository.CreateTestOrganizationAsync();
        var disabled = await organizationRepository.CreateTestOrganizationAsync();
        var notConfirmed = await organizationRepository.CreateTestOrganizationAsync();
        disabled.Enabled = false;
        await organizationRepository.ReplaceAsync(disabled);
        await organizationUserRepository.CreateConfirmedTestOrganizationUserAsync(withPlan, user);
        await organizationUserRepository.CreateConfirmedTestOrganizationUserAsync(withoutPlan, user);
        await organizationUserRepository.CreateConfirmedTestOrganizationUserAsync(disabled, user);
        await organizationUserRepository.CreateAcceptedTestOrganizationUserAsync(notConfirmed, user);
        var ownPlan = await accountPlanRepository.CreateAsync(new AccountPlan
        {
            UserId = user.Id,
            Type = AccountPlanType.Individual,
            ValidUntil = _validUntil,
        });
        var organizationPlan = await accountPlanRepository.CreateAsync(new AccountPlan
        {
            OrganizationId = withPlan.Id,
            Type = AccountPlanType.Business,
            SuspendedDate = _validUntil,
        });

        var sources = await accountPlanRepository.GetManySourcesByUserIdAsync(user.Id);

        Assert.Equal(3, sources.Count);
        var own = Assert.Single(sources, s => s.OrganizationId == null);
        Assert.Equal(ownPlan.Id, own.PlanId);
        Assert.Equal(AccountPlanType.Individual, own.Type);
        Assert.Equal(_validUntil, own.ValidUntil);
        var business = Assert.Single(sources, s => s.OrganizationId == withPlan.Id);
        Assert.Equal(organizationPlan.Id, business.PlanId);
        Assert.Equal(AccountPlanType.Business, business.Type);
        Assert.Equal(_validUntil, business.SuspendedDate);
        var unplanned = Assert.Single(sources, s => s.OrganizationId == withoutPlan.Id);
        Assert.Null(unplanned.PlanId);
        Assert.Null(unplanned.Type);
    }

    [Theory, DatabaseData]
    public async Task DeletingTheHolder_DeletesThePlan(
        IAccountPlanRepository accountPlanRepository,
        IOrganizationRepository organizationRepository,
        IUserRepository userRepository)
    {
        var organization = await organizationRepository.CreateTestOrganizationAsync();
        var user = await userRepository.CreateTestUserAsync();
        await accountPlanRepository.CreateAsync(new AccountPlan { OrganizationId = organization.Id });
        await accountPlanRepository.CreateAsync(new AccountPlan { UserId = user.Id });

        await organizationRepository.DeleteAsync(organization);
        await userRepository.DeleteAsync(user);

        Assert.Null(await accountPlanRepository.GetByOrganizationIdAsync(organization.Id));
        Assert.Null(await accountPlanRepository.GetByUserIdAsync(user.Id));
    }
}
