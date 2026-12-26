using System.Security.Cryptography;
using System.Text;

namespace Bit.Identity.IdentityServer.Protocol;

public static class HashExtensions
{
    /// <summary>
    /// Returns the base64 SHA-256 hash of the UTF-8 bytes of <paramref name="value"/>.
    /// </summary>
    /// <remarks>
    /// Only for values with enough randomness that nobody can guess them, such as API keys and token handles.
    /// A value that is not set gives an empty string, which is the hash of nothing. A client with such a secret can never
    /// authenticate.
    /// </remarks>
    public static string Sha256(this string? value) => string.IsNullOrEmpty(value)
        ? string.Empty
        : Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
