using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Bit.Setup;
using NSubstitute;

namespace Setup.Test;

public class ProgramTests
{
    [Fact(Explicit = true)]
    public async Task Install_Works()
    {
        var tempDir = Directory.CreateTempSubdirectory();
        try
        {
            var testApp = Substitute.For<Application>();
            testApp.RootDirectory.Returns(tempDir.FullName);
            testApp
                .ReadQuestion(Arg.Any<string>())
                .Returns(c =>
                {
                    var prompt = c.Arg<string>();
                    return prompt switch
                    {
                        "Do you have a SSL certificate to use?" => false,
                        "Do you want to generate a self-signed SSL certificate?" => true,
                        _ => throw new NotImplementedException(prompt),
                    };
                });

            Program.MainCore([
                "-install",
                "1",
                "-domain",
                "example.com",
                "-letsencrypt",
                "n",
                "-os",
                "lin",
                "-corev",
                "test-version-does-not-exist",
                "-webv",
                "test-version-does-not-exist",
                "-dbname",
                "test-db",
                "-keyconnectorv",
                "test-version-does-not-exist",
            ], testApp);

            // Assert SSL certificate details
            var baseDir = Path.Join(tempDir.FullName, "ssl", "self", "example.com");
            var certFile = new FileInfo(Path.Join(baseDir, "certificate.crt"));
            Assert.True(certFile.Exists);
            var cert = X509CertificateLoader.LoadCertificateFromFile(certFile.FullName);

            var hundredYearsFromNow = DateTime.Now.AddDays(36500);

            Assert.InRange(cert.NotAfter, hundredYearsFromNow.AddMinutes(-1), hundredYearsFromNow.AddMinutes(1));

            Assert.Equal("sha256RSA", cert.SignatureAlgorithm.FriendlyName);

            var names = cert.SubjectName.EnumerateRelativeDistinguishedNames().ToList();

            Assert.Equal(4, names.Count);

            Assert.Contains(names, n => n.GetSingleElementType().FriendlyName == "C" && n.GetSingleElementValue() == "GB");
            Assert.Contains(names, n => n.GetSingleElementType().FriendlyName == "O" && n.GetSingleElementValue() == "JAM IT & Design");
            Assert.Contains(names, n => n.GetSingleElementType().FriendlyName == "OU" && n.GetSingleElementValue() == "JAM Vault");
            Assert.Contains(names, n => n.GetSingleElementType().FriendlyName == "CN" && n.GetSingleElementValue() == "example.com");

            Assert.Equal(3, cert.Extensions.Count);
            var san = Assert.Single(cert.Extensions.OfType<X509SubjectAlternativeNameExtension>());
            var dns = Assert.Single(san.EnumerateDnsNames());
            Assert.Equal("example.com", dns);
            Assert.Empty(san.EnumerateIPAddresses());
            Assert.False(san.Critical);

            var basicConstraints = Assert.Single(cert.Extensions.OfType<X509BasicConstraintsExtension>());
            Assert.True(basicConstraints.CertificateAuthority);
            Assert.False(basicConstraints.HasPathLengthConstraint);
            Assert.Equal(0, basicConstraints.PathLengthConstraint);
            Assert.False(basicConstraints.Critical);

            var subjectKeyIdentifier = Assert.Single(cert.Extensions.OfType<X509SubjectKeyIdentifierExtension>());
            Assert.False(subjectKeyIdentifier.Critical);

            // Validate that the private key can be imported in PEM format
            using var rsa = RSA.Create();
            rsa.ImportFromPem(
                await File.ReadAllTextAsync(Path.Combine(baseDir, "private.key"), TestContext.Current.CancellationToken)
            );

            Assert.Equal(4096, rsa.KeySize);
            Assert.Equal("RSA", rsa.KeyExchangeAlgorithm);

            // The installer creates its own installation ID
            var env = await File.ReadAllLinesAsync(Path.Combine(tempDir.FullName, "env", "global.override.env"),
                TestContext.Current.CancellationToken);
            var id = Assert.Single(env, l => l.StartsWith("globalSettings__installation__id=")).Split('=')[1];
            Assert.NotEqual(Guid.Empty, Guid.Parse(id));
        }
        finally
        {
            tempDir.Delete(true);
        }
    }
}
