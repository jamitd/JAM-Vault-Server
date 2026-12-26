using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Entities.Provider;
using Bit.Core.Billing.Enums;
using Bit.Core.Billing.Payment.Models;
using Bit.Core.Billing.Providers.Models;
using Stripe;

namespace Bit.Core.Billing.Providers.Services.NoopImplementations;

public class NoopProviderBillingService : IProviderBillingService
{
    public Task AddExistingOrganization(Provider provider, Organization organization, string key) => throw new NotImplementedException();

    public Task ChangePlan(ChangeProviderPlanCommand command) => throw new NotImplementedException();

    public Task CreateCustomerForClientOrganization(Provider provider, Organization organization) => throw new NotImplementedException();

    public Task<byte[]> GenerateClientInvoiceReport(Guid providerId, string invoiceId) => throw new NotImplementedException();

    public Task<IEnumerable<AddableOrganization>> GetAddableOrganizations(Provider provider, Guid userId) => throw new NotImplementedException();

    public Task ScaleSeats(Provider provider, PlanType planType, int seatAdjustment) => throw new NotImplementedException();

    public Task<bool> SeatAdjustmentResultsInPurchase(Provider provider, PlanType planType, int seatAdjustment) => throw new NotImplementedException();

    public Task<Customer> SetupCustomer(Provider provider, TokenizedPaymentMethod paymentMethod, BillingAddress billingAddress) => throw new NotImplementedException();

    public Task<Subscription> SetupSubscription(Provider provider) => throw new NotImplementedException();

    public Task UpdateSeatMinimums(UpdateProviderSeatMinimumsCommand command) => throw new NotImplementedException();

    public Task UpdateProviderNameAndEmail(Provider provider) => throw new NotImplementedException();
}
