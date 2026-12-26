using Bit.Core.AdminConsole.Entities.Provider;
using Bit.Core.Billing.Enums;

namespace Bit.Core.AdminConsole.Providers.Interfaces.NoopImplementations;

public class NoopCreateProviderCommand : ICreateProviderCommand
{
    public Task CreateMspAsync(Provider provider, string ownerEmail, int teamsMinimumSeats, int enterpriseMinimumSeats) => throw new NotImplementedException();

    public Task CreateResellerAsync(Provider provider) => throw new NotImplementedException();

    public Task CreateBusinessUnitAsync(Provider provider, string ownerEmail, PlanType plan, int minimumSeats) => throw new NotImplementedException();
}
