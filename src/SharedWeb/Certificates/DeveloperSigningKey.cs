using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Bit.SharedWeb.Certificates;

/// <summary>
/// The signing key of a Development host that has no certificate.
/// </summary>
internal static class DeveloperSigningKey
{
    private const int KeySizeInBits = 2048;
    private const int KeyIdLengthInBytes = 16;

    public static RsaSecurityKey Create() => new(RSA.Create(KeySizeInBits))
    {
        KeyId = Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyIdLengthInBytes)),
    };

    /// <summary>
    /// Reads the key from <paramref name="path"/>. Creates the key and the file when there is none, so that tokens stay
    /// valid when the host restarts.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file does not hold a private RSA key.</exception>
    public static RsaSecurityKey LoadOrCreate(string path)
    {
        if (!File.Exists(path))
        {
            var created = Create();
            Write(path, created);
            return created;
        }

        var key = new JsonWebKey(File.ReadAllText(path));
        if (!key.HasPrivateKey || string.IsNullOrEmpty(key.KeyId)
            || !JsonWebKeyConverter.TryConvertToSecurityKey(key, out var securityKey)
            || securityKey is not RsaSecurityKey rsaKey)
        {
            throw new InvalidOperationException(
                $"{path} does not hold a private RSA key. Delete the file to create a new key.");
        }

        return new RsaSecurityKey(rsaKey.Rsa ?? RSA.Create(rsaKey.Parameters)) { KeyId = key.KeyId };
    }

    private static void Write(string path, RsaSecurityKey key)
    {
        var parameters = key.Rsa.ExportParameters(includePrivateParameters: true);
        var json = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
        {
            ["kty"] = JsonWebAlgorithmsKeyTypes.RSA,
            ["alg"] = SecurityAlgorithms.RsaSha256,
            ["kid"] = key.KeyId,
            ["n"] = Base64UrlEncoder.Encode(parameters.Modulus),
            ["e"] = Base64UrlEncoder.Encode(parameters.Exponent),
            ["d"] = Base64UrlEncoder.Encode(parameters.D),
            ["p"] = Base64UrlEncoder.Encode(parameters.P),
            ["q"] = Base64UrlEncoder.Encode(parameters.Q),
            ["dp"] = Base64UrlEncoder.Encode(parameters.DP),
            ["dq"] = Base64UrlEncoder.Encode(parameters.DQ),
            ["qi"] = Base64UrlEncoder.Encode(parameters.InverseQ),
        });

        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }
        using var file = new FileStream(path, options);
        file.Write(json);
    }
}
