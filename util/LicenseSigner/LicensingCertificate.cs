using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Bit.LicenseSigner;

/// <summary>
/// Creates the certificate that signs licenses. The .pfx holds the private key and must stay off every server.
/// The .cer holds only the public half and goes on each server so that it can check licenses.
/// </summary>
public static class LicensingCertificate
{
    public const string PrivateFileName = "licensing.pfx";
    public const string PublicFileName = "licensing.cer";
    public const int MinimumPasswordLength = 14;

    // Servers reject every license once the certificate expires, so it needs to outlive the licenses it signs.
    private const int _validYears = 20;

    // The highest count that .NET agrees to open again without custom limits.
    private const int _keyDerivationIterations = 300_000;

    public static void Create(string directory, string password)
    {
        if (password.Length < MinimumPasswordLength)
        {
            throw new ArgumentException($"The password must have at least {MinimumPasswordLength} characters.");
        }

        Directory.CreateDirectory(directory);

        using var key = RSA.Create(4096);
        var request = new CertificateRequest("CN=JAM Vault Licensing", key, HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(_validYears));

        var encryption = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, _keyDerivationIterations);
        WriteNewFile(Path.Combine(directory, PrivateFileName), certificate.ExportPkcs12(encryption, password),
            ownerOnly: true);
        WriteNewFile(Path.Combine(directory, PublicFileName), certificate.Export(X509ContentType.Cert),
            ownerOnly: false);
    }

    public static X509Certificate2 Load(string path, string password)
    {
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password);
        if (!certificate.HasPrivateKey)
        {
            certificate.Dispose();
            throw new ArgumentException("This certificate has no private key. Use the .pfx file.");
        }

        return certificate;
    }

    private static void WriteNewFile(string path, byte[] content, bool ownerOnly)
    {
        // CreateNew refuses to replace a file. Losing an existing key would mean reissuing every license.
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (ownerOnly && !OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using var stream = new FileStream(path, options);
        stream.Write(content);
    }
}
