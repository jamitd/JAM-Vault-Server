using Bit.Core.Billing.Enums;
using Bit.Core.Billing.Pricing;
using Bit.Core.Billing.Pricing.NoPaymentProcessor;
using Bit.Core.Exceptions;
using Bit.Core.Test.Billing.Mocks;
using OrganizationPlan = Bit.Core.Models.StaticStore.Plan;
using PremiumPlan = Bit.Core.Billing.Pricing.Premium.Plan;

#nullable enable

namespace Bit.IntegrationTestCommon;

/// <summary>
/// Serves <see cref="MockPlans"/>, so integration tests don't call the remote pricing service.
/// </summary>
public sealed class MockPricingClient : IPricingClient
{
    private readonly StaticPricingClient _premiumPlans = new();

    public Task<OrganizationPlan?> GetPlan(PlanType planType) =>
        Task.FromResult(MockPlans.Plans.SingleOrDefault(plan => plan.Type == planType));

    public async Task<OrganizationPlan> GetPlanOrThrow(PlanType planType) =>
        await GetPlan(planType) ?? throw new NotFoundException($"Could not find plan for type {planType}");

    public Task<List<OrganizationPlan>> ListPlans() => Task.FromResult(MockPlans.Plans);

    public Task<PremiumPlan> GetAvailablePremiumPlan() => _premiumPlans.GetAvailablePremiumPlan();

    public Task<List<PremiumPlan>> ListPremiumPlans() => _premiumPlans.ListPremiumPlans();
}
