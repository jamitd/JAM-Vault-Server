using Bit.Identity.IdentityServer.Protocol;
using Bit.Identity.IdentityServer.SignIn;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.SignIn;

public class ClientSecretValidatorTests
{
    [Theory]
    [InlineData("first")]
    [InlineData("second")]
    public void IsValid_OneOfTheSecrets_ReturnsTrue(string secret)
    {
        var client = CreateClient("first".Sha256(), "second".Sha256());

        Assert.True(ClientSecretValidator.IsValid(client, secret));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("First")]
    [InlineData("first ")]
    public void IsValid_AnythingElse_ReturnsFalse(string? secret)
    {
        Assert.False(ClientSecretValidator.IsValid(CreateClient("first".Sha256()), secret));
    }

    [Fact]
    public void IsValid_HashSentAsSecret_ReturnsFalse()
    {
        var hash = "first".Sha256();

        Assert.False(ClientSecretValidator.IsValid(CreateClient(hash), hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64")]
    [InlineData("c2hvcnQ=")]
    public void IsValid_ClientWithoutAUsableHash_ReturnsFalse(string storedHash)
    {
        var client = CreateClient(storedHash);

        Assert.False(ClientSecretValidator.IsValid(client, storedHash));
        Assert.False(ClientSecretValidator.IsValid(client, ""));
        Assert.False(ClientSecretValidator.IsValid(client, "short"));
    }

    [Fact]
    public void IsValid_ClientWithoutSecrets_ReturnsFalse()
    {
        Assert.False(ClientSecretValidator.IsValid(CreateClient(), "first"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Sha256_NoValue_IsAHashThatNoSecretHas(string? value)
    {
        Assert.Equal("", value.Sha256());
    }

    private static Client CreateClient(params string[] hashes) =>
        new() { ClientSecrets = [.. hashes.Select(hash => new Secret(hash))] };
}
