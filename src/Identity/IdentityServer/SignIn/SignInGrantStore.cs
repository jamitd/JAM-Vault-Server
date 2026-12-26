using System.Buffers.Text;
using System.Security.Cryptography;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Models.Data;
using Bit.Core.Auth.Repositories;
using Bit.Identity.IdentityServer.Protocol;
using Microsoft.AspNetCore.DataProtection;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Keeps refresh tokens and authorization codes in the database.
/// </summary>
/// <remarks>
/// An app gets a random handle. The database gets only the hash of the handle, and the contents of the grant encrypted
/// for that hash. Someone who can read the table cannot sign in with it, and someone who can write to it cannot move the
/// contents of one grant to another.
/// </remarks>
public class SignInGrantStore(
    IGrantRepository grantRepository,
    IDataProtectionProvider dataProtectionProvider,
    TimeProvider timeProvider)
{
    private const int HandleLengthInBytes = 32;

    public static string CreateHandle() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(HandleLengthInBytes));

    /// <summary>
    /// Finds a grant that is still valid, with its contents decrypted. Null when there is none for the handle.
    /// </summary>
    public async Task<IGrant?> FindAsync(string type, string handle)
    {
        var key = GetKey(type, handle);
        var grant = await grantRepository.GetByKeyAsync(key);
        if (grant is null || grant.Type != type || grant.ExpirationDate is not { } expirationDate
            || ToUtc(expirationDate) <= timeProvider.GetUtcNow().UtcDateTime)
        {
            return null;
        }

        try
        {
            return new Grant
            {
                Key = grant.Key,
                Type = grant.Type,
                SubjectId = grant.SubjectId,
                SessionId = grant.SessionId,
                ClientId = grant.ClientId,
                Description = grant.Description,
                CreationDate = ToUtc(grant.CreationDate),
                ExpirationDate = ToUtc(expirationDate),
                ConsumedDate = grant.ConsumedDate,
                Data = GetProtector(type, key).Unprotect(grant.Data),
            };
        }
        catch (CryptographicException)
        {
            // Not written by this service, or encrypted with a key that is gone.
            return null;
        }
    }

    /// <summary>
    /// Saves a grant under the handle, and replaces the one that is there.
    /// </summary>
    public Task SaveAsync(SignInGrant grant)
    {
        var key = GetKey(grant.Type, grant.Handle);
        return grantRepository.SaveAsync(new Grant
        {
            Key = key,
            Type = grant.Type,
            SubjectId = grant.SubjectId,
            SessionId = grant.SessionId,
            ClientId = grant.ClientId,
            CreationDate = grant.CreationDate,
            ExpirationDate = grant.ExpirationDate,
            Data = GetProtector(grant.Type, key).Protect(grant.Contents),
        });
    }

    private static string GetKey(string type, string handle) => $"{handle}:{type}".Sha256();

    private IDataProtector GetProtector(string type, string key) =>
        dataProtectionProvider.CreateProtector(nameof(SignInGrantStore), type, key);

    private static DateTime ToUtc(DateTime date) =>
        date.Kind == DateTimeKind.Local ? date.ToUniversalTime() : DateTime.SpecifyKind(date, DateTimeKind.Utc);
}

/// <param name="Type">One of <see cref="SignInGrantTypes"/>.</param>
/// <param name="Handle">The value that the app gets.</param>
/// <param name="Contents">What OpenIddict needs to redeem the grant.</param>
public record SignInGrant(
    string Type,
    string Handle,
    string ClientId,
    string SubjectId,
    string? SessionId,
    DateTime CreationDate,
    DateTime ExpirationDate,
    string Contents);

public static class SignInGrantTypes
{
    public const string RefreshToken = "refresh_token";
    public const string AuthorizationCode = "authorization_code";
}
