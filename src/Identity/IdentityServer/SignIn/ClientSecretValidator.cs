using System.Security.Cryptography;
using System.Text;
using Bit.Identity.IdentityServer.Protocol;

namespace Bit.Identity.IdentityServer.SignIn;

internal static class ClientSecretValidator
{
    /// <summary>
    /// Compares <paramref name="secret"/> with the hashes the client may use, in time that does not depend on how
    /// much of it is right.
    /// </summary>
    public static bool IsValid(Client client, string? secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return false;
        }

        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        var isValid = false;
        foreach (var candidate in client.ClientSecrets)
        {
            isValid |= CryptographicOperations.FixedTimeEquals(actual, Decode(candidate.Value));
        }
        return isValid;
    }

    private static ReadOnlySpan<byte> Decode(string hash)
    {
        var bytes = new byte[SHA256.HashSizeInBytes];
        return Convert.TryFromBase64String(hash, bytes, out var written) ? bytes.AsSpan(0, written) : [];
    }
}
