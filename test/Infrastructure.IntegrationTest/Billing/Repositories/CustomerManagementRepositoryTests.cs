using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Enums;
using Bit.Core.Platform.AdminActivity;
using Bit.Core.Repositories;
using Bit.Infrastructure.IntegrationTest.AdminConsole;
using Xunit;

namespace Bit.Infrastructure.IntegrationTest.Billing.Repositories;

public class CustomerManagementRepositoryTests
{
    private static readonly DateTime _now = new(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    [Theory, DatabaseData]
    public async Task Discount_RoundTrips_AndGoesWithItsPlan(
        IAccountPlanDiscountRepository discountRepository,
        IAccountPlanRepository accountPlanRepository,
        IUserRepository userRepository)
    {
        var user = await userRepository.CreateTestUserAsync();
        var plan = await accountPlanRepository.CreateAsync(new AccountPlan
        {
            UserId = user.Id,
            Type = AccountPlanType.Individual,
        });
        var discount = await discountRepository.CreateAsync(new AccountPlanDiscount
        {
            AccountPlanId = plan.Id,
            PercentOff = 25,
            Duration = AccountPlanDiscountDuration.EveryPayment,
            Source = AccountPlanDiscountSource.BusinessLeaver,
            Reason = "Left a business",
        });

        discount.PercentOff = 100;
        await discountRepository.ReplaceAsync(discount);

        var actual = await discountRepository.GetByAccountPlanIdAsync(plan.Id);
        Assert.NotNull(actual);
        Assert.Equal(discount.Id, actual.Id);
        Assert.Equal(100, actual.PercentOff);
        Assert.Equal(AccountPlanDiscountDuration.EveryPayment, actual.Duration);
        Assert.Equal(AccountPlanDiscountSource.BusinessLeaver, actual.Source);
        Assert.Equal("Left a business", actual.Reason);
        await Assert.ThrowsAnyAsync<Exception>(() => discountRepository.CreateAsync(
            new AccountPlanDiscount { AccountPlanId = plan.Id, PercentOff = 1, Reason = "Second" }));

        await userRepository.DeleteAsync(user);
        Assert.Null(await discountRepository.GetByAccountPlanIdAsync(plan.Id));
    }

    [Theory, DatabaseData]
    public async Task Invitation_RoundTrips_OncePerAddress(IAccountInvitationRepository invitationRepository)
    {
        var invitation = await invitationRepository.CreateAsync(Invitation($"{Guid.NewGuid()}@example.com"));

        invitation.SentDate = _now.AddDays(3);
        await invitationRepository.ReplaceAsync(invitation);

        var actual = await invitationRepository.GetByEmailAsync(invitation.Email);
        Assert.NotNull(actual);
        Assert.Equal(invitation.Id, actual.Id);
        Assert.Equal(_now.AddDays(3), actual.SentDate);
        Assert.Equal(_now.AddYears(1), actual.ValidUntil);
        Assert.Equal((byte?)50, actual.PercentOff);
        await Assert.ThrowsAnyAsync<Exception>(() => invitationRepository.CreateAsync(Invitation(invitation.Email)));

        await invitationRepository.DeleteAsync(invitation);
        Assert.Null(await invitationRepository.GetByEmailAsync(invitation.Email));
    }

    [Theory, DatabaseData]
    public async Task TwoStep_RoundTrips_OncePerAdmin(IAdminTwoStepRepository twoStepRepository)
    {
        var twoStep = await twoStepRepository.CreateAsync(TwoStep($"{Guid.NewGuid()}@example.com"));

        twoStep.LastUsedStep = long.MaxValue;
        twoStep.FailedAttempts = 5;
        twoStep.LockedUntil = _now;
        await twoStepRepository.ReplaceAsync(twoStep);

        var actual = await twoStepRepository.GetByEmailAsync(twoStep.Email);
        Assert.NotNull(actual);
        Assert.Equal(twoStep.ProtectedSecret, actual.ProtectedSecret);
        Assert.Equal(long.MaxValue, actual.LastUsedStep);
        Assert.Equal(5, actual.FailedAttempts);
        Assert.Equal(_now, actual.LockedUntil);
        await Assert.ThrowsAnyAsync<Exception>(() => twoStepRepository.CreateAsync(TwoStep(twoStep.Email)));
    }

    [Theory, DatabaseData]
    public async Task Activity_ReadsNewestFirst(IAdminActivityRepository activityRepository)
    {
        var target = Guid.NewGuid();
        for (var day = 0; day < 3; day++)
        {
            await activityRepository.CreateAsync(new AdminActivity
            {
                AdminEmail = "admin@example.com",
                Type = AdminActivityType.FreeTimeAdded,
                TargetType = AdminActivityTargetType.User,
                TargetId = target,
                Detail = $"{day} days",
                CreationDate = _now.AddDays(day),
            });
        }

        var all = await activityRepository.GetManyAsync(target, 0, 10);
        Assert.Equal(["2 days", "1 days", "0 days"], all.Select(a => a.Detail));
        Assert.All(all, a => Assert.Equal(AdminActivityType.FreeTimeAdded, a.Type));

        Assert.Equal("1 days", Assert.Single(await activityRepository.GetManyAsync(target, 1, 1)).Detail);
        Assert.Equal(3, (await activityRepository.GetManyAsync(null, 0, 3)).Count);
    }

    [Theory, DatabaseData]
    public async Task Search_FindsEveryKindOfCustomer(
        ICustomerRepository customerRepository,
        IAccountPlanRepository accountPlanRepository,
        IAccountInvitationRepository invitationRepository,
        IOrganizationRepository organizationRepository,
        IOrganizationUserRepository organizationUserRepository,
        IUserRepository userRepository)
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var business = await organizationRepository.CreateTestOrganizationAsync(identifier: tag);
        var family = await organizationRepository.CreateTestOrganizationAsync(identifier: tag);
        family.Status = OrganizationStatusType.Pending;
        await organizationRepository.ReplaceAsync(family);
        var member = await userRepository.CreateTestUserAsync(tag);
        await organizationUserRepository.CreateTestOrganizationUserAsync(business, member);
        var inGrace = await userRepository.CreateTestUserAsync(tag);
        var ended = await userRepository.CreateTestUserAsync(tag);
        var noPlan = await userRepository.CreateTestUserAsync(tag);
        var invitation = await invitationRepository.CreateAsync(Invitation($"invited{tag}@example.com"));

        await CreatePlanAsync(AccountPlanType.Business, organizationId: business.Id, suspended: true);
        await CreatePlanAsync(AccountPlanType.Family, organizationId: family.Id);
        await CreatePlanAsync(AccountPlanType.Individual, userId: inGrace.Id, validUntil: _now.AddDays(-13));
        await CreatePlanAsync(AccountPlanType.Individual, userId: ended.Id, validUntil: _now.AddDays(-14));

        // The member belongs to the business, so they are not a customer of their own.
        Assert.Equal(
            Sorted(business.Id, family.Id, inGrace.Id, ended.Id, noPlan.Id, invitation.Id),
            Sorted(await SearchAsync(CustomerFilter.All)));
        Assert.Equal(Sorted(family.Id, invitation.Id), Sorted(await SearchAsync(CustomerFilter.Invited)));
        Assert.Equal([inGrace.Id], await SearchAsync(CustomerFilter.EndingSoon));
        Assert.Equal(Sorted(business.Id, ended.Id), Sorted(await SearchAsync(CustomerFilter.ViewOnly)));
        Assert.Equal([noPlan.Id], await SearchAsync(CustomerFilter.NoPlan));
        Assert.Equal(Sorted(inGrace.Id, ended.Id, invitation.Id),
            Sorted(await SearchAsync(CustomerFilter.All, AccountPlanType.Individual)));

        var firstPage = await SearchAsync(CustomerFilter.All, take: 4);
        var secondPage = await SearchAsync(CustomerFilter.All, skip: 4, take: 4);
        Assert.Equal(4, firstPage.Count);
        Assert.Equal(2, secondPage.Count);
        Assert.Empty(firstPage.Intersect(secondPage));

        // A business is found by a member's address too.
        var byMember = await customerRepository.SearchAsync(
            Search(member.Email.ToUpperInvariant(), null, CustomerFilter.All, 0, 10));
        var found = Assert.Single(byMember);
        Assert.Equal(business.Id, found.Id);
        Assert.Equal(CustomerKind.Organization, found.Kind);
        Assert.Equal(AccountPlanType.Business, found.Type);
        Assert.Equal(_now, found.SuspendedDate);

        // A wildcard is ordinary text.
        Assert.Empty(await customerRepository.SearchAsync(Search($"%{tag}_%", null, CustomerFilter.All, 0, 10)));

        // Other tests share the database, so only a lower limit is certain.
        var counts = await customerRepository.GetCountsAsync(_now);
        Assert.All(
            [counts.Businesses, counts.Individuals / 2, counts.NoPlan, counts.Invited / 2, counts.ViewOnly / 2],
            count => Assert.True(count >= 1));

        Task CreatePlanAsync(AccountPlanType type, Guid? organizationId = null, Guid? userId = null,
            DateTime? validUntil = null, bool suspended = false) =>
            accountPlanRepository.CreateAsync(new AccountPlan
            {
                OrganizationId = organizationId,
                UserId = userId,
                Type = type,
                ValidUntil = validUntil,
                SuspendedDate = suspended ? _now : null,
            });

        async Task<List<Guid>> SearchAsync(
            CustomerFilter filter, AccountPlanType? type = null, int skip = 0, int take = 20) =>
            (await customerRepository.SearchAsync(Search(tag, type, filter, skip, take))).Select(c => c.Id).ToList();
    }

    private static CustomerSearch Search(
        string text, AccountPlanType? type, CustomerFilter filter, int skip, int take) =>
        new(text, type, filter, _now, _now.AddDays(30), skip, take);

    private static List<Guid> Sorted(params IEnumerable<Guid> ids) => ids.Order().ToList();

    private static AccountInvitation Invitation(string email) => new()
    {
        Email = email,
        ValidUntil = _now.AddYears(1),
        PercentOff = 50,
        DiscountReason = "Reason",
        SentDate = _now,
    };

    private static AdminTwoStep TwoStep(string email) => new()
    {
        Email = email,
        ProtectedSecret = "protected",
        RecoveryCodeHash = "hash",
    };
}
