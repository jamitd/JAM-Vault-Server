using System.Globalization;
using System.Text.Json;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.Auth.Enums;
using Bit.Core.Entities;
using Bit.Core.Utilities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Core.Partner;

public interface IPartnerApprovalCode
{
    /// <summary>The kinds of two-step login that the user has turned on and can approve with.</summary>
    Task<IReadOnlyList<TwoFactorProviderType>> GetProvidersAsync(User user);

    /// <summary>What a security key has to sign, or null when the user has none.</summary>
    Task<string?> CreateSecurityKeyChallengeAsync(User user);

    /// <summary>
    /// Checks a new two-step code. Callers must check one code at a time for each user, or the limit on wrong codes
    /// could be passed.
    /// </summary>
    /// <returns>Null when the code is right.</returns>
    Task<Error?> CheckAsync(User user, TwoFactorProviderType provider, string code);
}

public class PartnerApprovalCode(
    UserManager<User> userManager,
    [FromKeyedServices("persistent")] IDistributedCache cache) : IPartnerApprovalCode
{
    public const int MaxWrongCodes = 5;
    private static readonly TimeSpan _wrongCodesExpireAfter = TimeSpan.FromMinutes(15);

    // Someone who can read the owner's email could use a code sent by email, so that kind does not count.
    private static readonly TwoFactorProviderType[] _allowed =
        [TwoFactorProviderType.WebAuthn, TwoFactorProviderType.Authenticator, TwoFactorProviderType.YubiKey];

    public async Task<IReadOnlyList<TwoFactorProviderType>> GetProvidersAsync(User user)
    {
        var valid = await userManager.GetValidTwoFactorProvidersAsync(user);
        return [.. _allowed.Where(p => valid.Contains(CoreHelpers.CustomProviderName(p)))];
    }

    public async Task<string?> CreateSecurityKeyChallengeAsync(User user) =>
        (await GetProvidersAsync(user)).Contains(TwoFactorProviderType.WebAuthn)
            ? await userManager.GenerateTwoFactorTokenAsync(
                user, CoreHelpers.CustomProviderName(TwoFactorProviderType.WebAuthn))
            : null;

    public async Task<Error?> CheckAsync(User user, TwoFactorProviderType provider, string code)
    {
        var providers = await GetProvidersAsync(user);
        if (providers.Count == 0)
        {
            return new PartnerTwoStepNeeded();
        }

        var cacheKey = $"PartnerApproval_WrongCodes_{user.Id}";
        var wrongCodes = int.TryParse(await cache.GetStringAsync(cacheKey), CultureInfo.InvariantCulture, out var count)
            ? count
            : 0;
        if (wrongCodes >= MaxWrongCodes)
        {
            return new PartnerTooManyWrongCodes();
        }

        if (providers.Contains(provider) && await IsRightAsync(user, provider, code))
        {
            await cache.RemoveAsync(cacheKey);
            return null;
        }

        await cache.SetStringAsync(
            cacheKey,
            (wrongCodes + 1).ToString(CultureInfo.InvariantCulture),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = _wrongCodesExpireAfter });
        return new PartnerWrongCode();
    }

    private async Task<bool> IsRightAsync(User user, TwoFactorProviderType provider, string code)
    {
        try
        {
            return await userManager.VerifyTwoFactorTokenAsync(user, CoreHelpers.CustomProviderName(provider), code);
        }
        catch (JsonException)
        {
            // A security key's answer is JSON. Anything else counts as a wrong code.
            return false;
        }
    }
}
