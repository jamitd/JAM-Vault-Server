using System.Text;
using Bit.Core.Settings;
using Bit.SharedWeb.Certificates;
using Bit.SharedWeb.Utilities;
using Bit.Test.Common.Helpers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

#nullable enable

namespace Bit.SharedWeb.Test.Certificates;

public class SigningKeySetTests
{
    private static readonly byte[] _message = Encoding.UTF8.GetBytes("header.payload");

    [Fact]
    public void FromCertificates_ActiveKey_SignsWhatThePublishedKeyVerifies()
    {
        using var active = TestCertificates.Create("CN=Active");
        using var retired = TestCertificates.Create("CN=Retired");

        var keys = SigningKeySet.FromCertificates(active, [retired]);

        var signature = Sign(keys);
        Assert.Equal(keys.Active.Kid, keys.Published[0].KeyId);
        Assert.True(Verify(keys.Published[0], signature));
        Assert.False(Verify(keys.Published[1], signature));
    }

    [Fact]
    public void ToPublicJsonWebKey_HasNoPrivatePart()
    {
        using var active = TestCertificates.Create();

        var key = SigningKeySet.FromCertificates(active, []).Published.Single().ToPublicJsonWebKey();

        Assert.False(key.HasPrivateKey);
        Assert.All(new[] { key.D, key.DP, key.DQ, key.P, key.Q, key.QI, key.K }, Assert.Null);
        Assert.Equal(active.RawData, Convert.FromBase64String(Assert.Single(key.X5c)));
    }

    [Fact]
    public void FromCertificates_ActiveCertificateIsNotRsa_Throws()
    {
        using var active = TestCertificates.CreateEcdsa();

        Assert.Throws<InvalidOperationException>(() => SigningKeySet.FromCertificates(active, []));
    }

    [Fact]
    public void DeveloperKey_IsReadBackFromItsFile()
    {
        var directory = TestCertificates.CreateSubdirectory();

        var first = GetDevelopmentKeys(directory);
        var second = GetDevelopmentKeys(directory);

        Assert.Equal(first.Active.Kid, second.Active.Kid);
        Assert.True(Verify(first.Published.Single(), Sign(second)));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite,
                File.GetUnixFileMode(Path.Combine(directory, "signingkey.jwk")));
        }
    }

    [Fact]
    public void DeveloperKey_WithoutADirectory_IsDifferentEachTime()
    {
        Assert.NotEqual(GetDevelopmentKeys(null).Active.Kid, GetDevelopmentKeys(null).Active.Kid);
    }

    [Theory]
    [InlineData("""{"kty":"RSA","kid":"id","n":"AQAB","e":"AQAB"}""")]
    [InlineData("""{"kty":"oct","kid":"id","k":"AQAB"}""")]
    public void DeveloperKey_FileWithoutAPrivateRsaKey_Throws(string contents)
    {
        var directory = TestCertificates.CreateSubdirectory();
        File.WriteAllText(Path.Combine(directory, "signingkey.jwk"), contents);

        var exception = Assert.Throws<InvalidOperationException>(() => GetDevelopmentKeys(directory));

        Assert.Contains("does not hold a private RSA key", exception.Message);
    }

    private static SigningKeySet GetDevelopmentKeys(string? directory)
    {
        var environment = Substitute.For<IWebHostEnvironment>();
        environment.EnvironmentName.Returns("Development");
        var globalSettings = new GlobalSettings { DevelopmentDirectory = directory };
        globalSettings.Storage.ConnectionString = null!;

        var services = new ServiceCollection();
        services.AddIdentityServerCertificate(environment, globalSettings);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<SigningKeySet>();
    }

    private static byte[] Sign(SigningKeySet keys)
    {
        using var signer = keys.Active.Key.CryptoProviderFactory.CreateForSigning(keys.Active.Key, keys.Active.Algorithm);
        return signer.Sign(_message);
    }

    private static bool Verify(PublishedSigningKey key, byte[] signature)
    {
        var publicKey = key.ToPublicJsonWebKey();
        using var verifier = publicKey.CryptoProviderFactory.CreateForVerifying(publicKey, publicKey.Alg);
        return verifier.Verify(_message, signature);
    }
}
