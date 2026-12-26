using System.Collections.Specialized;
using System.Security.Cryptography;
using System.Text;
using Bit.Core.Auth.Identity;
using Bit.Core.Settings;
using Bit.Identity.IdentityServer.Protocol;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Checks the signed JWT that a client proves who it is with (<c>private_key_jwt</c>, RFC 7523).
/// </summary>
internal sealed class ClientAssertionValidator(
    [FromKeyedServices("persistent")] IDistributedCache cache,
    GlobalSettings globalSettings,
    TimeProvider timeProvider,
    ILogger<ClientAssertionValidator> logger) : IDisposable
{
    public const string AssertionType = "urn:ietf:params:oauth:client-assertion-type:jwt-bearer";

    private const int _minimumIdLength = 16;
    private const int _maximumIdLength = 128;

    private static readonly TimeSpan _maximumLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan _clockSkew = TimeSpan.FromSeconds(30);

    private readonly JsonWebTokenHandler _handler = new();

    // The cache cannot check and store in one step, so two requests with the same assertion take turns.
    private readonly SemaphoreSlim _useLock = new(1, 1);

    public async Task<bool> IsValidAsync(Client client, NameValueCollection form, CancellationToken ct)
    {
        var assertion = form[OidcConstants.TokenRequest.ClientAssertion];
        if (form[OidcConstants.TokenRequest.ClientAssertionType] != AssertionType
            || assertion is null or { Length: 0 or > InputLimits.ClientAssertion })
        {
            return false;
        }

        var keys = client.AssertionKeys.Select(ReadKey).ToList();
        try
        {
            return await IsValidAsync(client, assertion, keys, ct);
        }
        finally
        {
            keys.ForEach(key => key.ECDsa.Dispose());
        }
    }

    public void Dispose() => _useLock.Dispose();

    private static ECDsaSecurityKey ReadKey(AssertionKey key)
    {
        var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key.Value), out _);
        // Without this, the factory would keep using a key after it is disposed.
        return new ECDsaSecurityKey(ecdsa)
        {
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false },
        };
    }

    private async Task<bool> IsValidAsync(Client client, string assertion, IEnumerable<SecurityKey> keys,
        CancellationToken ct)
    {
        var result = await _handler.ValidateTokenAsync(assertion, new TokenValidationParameters
        {
            ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256],
            IssuerSigningKeys = keys,
            TryAllIssuerSigningKeys = true,
            ValidIssuer = client.ClientId,
            ValidAudience = globalSettings.BaseServiceUri.Identity + SignInEndpoints.Token,
            // Checked below, against the clock of this service.
            ValidateLifetime = false,
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token)
        {
            // The type only. The message can repeat what was sent.
            logger.LogWarning("The assertion of client {ClientId} was refused: {Reason}.", client.ClientId,
                result.Exception?.GetType().Name);
            return false;
        }

        if (token.Subject != client.ClientId || !IsCurrent(token)
            || token.Id is not { Length: >= _minimumIdLength and <= _maximumIdLength })
        {
            logger.LogWarning("The assertion of client {ClientId} has a wrong subject, time or id.", client.ClientId);
            return false;
        }

        if (!await TryUseAsync(client, token, ct))
        {
            logger.LogWarning("The assertion of client {ClientId} was used before.", client.ClientId);
            return false;
        }

        return true;
    }

    private bool IsCurrent(JsonWebToken token)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        // Both are DateTime.MinValue when the token does not have them.
        return token.ValidTo > now - _clockSkew
            && token.ValidTo <= now + _maximumLifetime + _clockSkew
            && token.ValidFrom <= now + _clockSkew;
    }

    private async Task<bool> TryUseAsync(Client client, JsonWebToken token, CancellationToken ct)
    {
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.Id)));
        var key = $"client-assertion:{client.ClientId}:{id}";
        await _useLock.WaitAsync(ct);
        try
        {
            if (await cache.GetAsync(key, ct) is not null)
            {
                return false;
            }

            await cache.SetAsync(key, [1], new DistributedCacheEntryOptions
            {
                // Longer than any assertion is valid, whichever clock the cache goes by.
                AbsoluteExpirationRelativeToNow = 2 * (_maximumLifetime + _clockSkew),
            }, ct);
            return true;
        }
        finally
        {
            _useLock.Release();
        }
    }
}
