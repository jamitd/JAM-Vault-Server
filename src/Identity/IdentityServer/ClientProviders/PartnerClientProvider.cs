using System.Security.Cryptography;
using Bit.Core.Auth.IdentityServer;
using Bit.Core.Partner;
using Bit.Identity.IdentityServer.Protocol;
using Microsoft.Extensions.Options;

namespace Bit.Identity.IdentityServer.ClientProviders;

/// <summary>
/// The customer portal, which signs in with its own private key.
/// </summary>
internal class PartnerClientProvider(IOptionsMonitor<PartnerSettings> settings) : IClientProvider
{
    public const string ClientId = "jam-customer-portal";

    private const int _accessTokenLifetimeInSeconds = 15 * 60;
    private const int _maximumKeys = 2;
    private const string _p256 = "1.2.840.10045.3.1.7";

    public Task<Client?> GetAsync(string identifier)
    {
        var current = settings.CurrentValue;
        var keys = current.Enabled && identifier == ClientId ? ReadKeys(current.PublicKeys) : [];
        return Task.FromResult(keys.Count == 0
            ? null
            : new Client
            {
                ClientId = ClientId,
                AssertionKeys = keys,
                AllowedScopes = [ApiScopes.ApiPartner],
                AllowedGrantTypes = GrantTypes.ClientCredentials,
                AccessTokenLifetime = _accessTokenLifetimeInSeconds,
            });
    }

    private static List<AssertionKey> ReadKeys(string publicKeys)
    {
        var values = publicKeys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (values.Length > _maximumKeys)
        {
            throw new InvalidOperationException(
                $"globalSettings:partner:publicKeys has more than {_maximumKeys} keys.");
        }

        return [.. values.Select(CheckKey)];
    }

    private static AssertionKey CheckKey(string value)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(value), out _);
            if (key.ExportParameters(false).Curve.Oid.Value != _p256)
            {
                throw new CryptographicException("The key is on another curve.");
            }

            return new AssertionKey(value);
        }
        catch (Exception e) when (e is FormatException or CryptographicException)
        {
            throw new InvalidOperationException(
                "globalSettings:partner:publicKeys must be P-256 public keys in base64, separated by commas.", e);
        }
    }
}
