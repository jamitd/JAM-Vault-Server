using Bit.Core.AdminConsole.Entities.Provider;
using Bit.Core.Billing.Providers.Models;

namespace Bit.Core.Billing.Providers.Queries.NoopImplementations;

public class NoopGetProviderWarningsQuery : IGetProviderWarningsQuery
{
    public Task<ProviderWarnings?> Run(Provider provider) => throw new NotImplementedException();
}
