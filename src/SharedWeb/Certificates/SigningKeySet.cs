using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.IdentityModel.Tokens;

namespace Bit.SharedWeb.Certificates;

/// <summary>
/// The keys of the sign-in service. <see cref="Active"/> signs tokens. <see cref="Published"/> holds every key that
/// other services accept, which includes the active one.
/// </summary>
public sealed record SigningKeySet(SigningCredentials Active, IReadOnlyList<PublishedSigningKey> Published)
{
    /// <summary>
    /// Signs with <paramref name="active"/>, and publishes each certificate once.
    /// </summary>
    /// <exception cref="InvalidOperationException">The active certificate has no private RSA key.</exception>
    public static SigningKeySet FromCertificates(X509Certificate2 active, IEnumerable<X509Certificate2> published)
    {
        var privateKey = active.GetRSAPrivateKey()
            ?? throw new InvalidOperationException("The active signing certificate does not have a private RSA key.");

        return new SigningKeySet(
            new SigningCredentials(new RsaSecurityKey(privateKey) { KeyId = PublishedSigningKey.GetKeyId(active) },
                SecurityAlgorithms.RsaSha256),
            [.. published.Prepend(active)
                .DistinctBy(certificate => certificate.Thumbprint)
                .Select(PublishedSigningKey.FromCertificate)]);
    }

    /// <summary>
    /// Signs with a key that only a Development host uses.
    /// </summary>
    public static SigningKeySet FromDeveloperKey(RsaSecurityKey key) => new(
        new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        [new PublishedSigningKey(key.KeyId, key.Rsa.ExportParameters(includePrivateParameters: false), null)]);
}

/// <summary>
/// The public half of a signing key.
/// </summary>
public sealed record PublishedSigningKey(string KeyId, RSAParameters PublicKey, X509Certificate2? Certificate)
{
    /// <exception cref="InvalidOperationException">The certificate has no RSA key.</exception>
    public static PublishedSigningKey FromCertificate(X509Certificate2 certificate)
    {
        using var publicKey = certificate.GetRSAPublicKey()
            ?? throw new InvalidOperationException("The signing certificate does not have an RSA key.");
        return new PublishedSigningKey(GetKeyId(certificate),
            publicKey.ExportParameters(includePrivateParameters: false), certificate);
    }

    public static string GetKeyId(X509Certificate2 certificate) =>
        certificate.Thumbprint + SecurityAlgorithms.RsaSha256;

    public JsonWebKey ToPublicJsonWebKey()
    {
        var key = new JsonWebKey
        {
            Kid = KeyId,
            Kty = JsonWebAlgorithmsKeyTypes.RSA,
            Use = JsonWebKeyUseNames.Sig,
            Alg = SecurityAlgorithms.RsaSha256,
            E = Base64UrlEncoder.Encode(PublicKey.Exponent),
            N = Base64UrlEncoder.Encode(PublicKey.Modulus),
        };
        if (Certificate is not null)
        {
            key.X5t = Base64UrlEncoder.Encode(Certificate.GetCertHash());
            key.X5c.Add(Convert.ToBase64String(Certificate.RawData));
        }
        return key;
    }
}
