using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Entities.Provider;

namespace Bit.Core.AdminConsole.Providers.Interfaces.NoopImplementations;

public class NoopRemoveOrganizationFromProviderCommand : IRemoveOrganizationFromProviderCommand
{
    public Task RemoveOrganizationFromProvider(
        Provider provider,
        ProviderOrganization providerOrganization,
        Organization organization) => throw new NotImplementedException();
}
