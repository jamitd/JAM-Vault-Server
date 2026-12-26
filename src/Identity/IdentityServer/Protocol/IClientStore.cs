namespace Bit.Identity.IdentityServer.Protocol;

public interface IClientStore
{
    Task<Client?> FindClientByIdAsync(string clientId, CancellationToken ct);
}
