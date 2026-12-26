using System.Security.Cryptography;
using Bit.Core.Partner;
using Bit.Identity.IdentityServer.ClientProviders;
using Bit.Identity.IdentityServer.Protocol;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.ClientProviders;

public class PartnerClientProviderTests
{
    [Fact]
    public async Task GetAsync_WithTwoKeys_ReturnsAClientForThePartnerScopeOnly()
    {
        var client = await GetAsync($"{CreateKey()},{CreateKey()}");

        Assert.Equal(2, client!.AssertionKeys.Count);
        Assert.Equal(["api.partner"], client.AllowedScopes);
        Assert.Equal(["client_credentials"], client.AllowedGrantTypes);
        Assert.Empty(client.ClientSecrets);
        Assert.True(client.RequireClientSecret);
    }

    [Fact]
    public async Task GetAsync_SwitchedOffOrWithoutKeysOrByAnotherName_ReturnsNull()
    {
        Assert.Null(await GetAsync(CreateKey(), enabled: false));
        Assert.Null(await GetAsync(string.Empty));
        Assert.Null(await GetAsync(CreateKey(), identifier: "something"));
    }

    [Fact]
    public async Task GetAsync_WithKeysThatCannotBeUsed_Throws()
    {
        await AssertThrowsAsync("nonsense");
        await AssertThrowsAsync("AAAA");
        await AssertThrowsAsync(CreateKey(ECCurve.NamedCurves.nistP384));
        await AssertThrowsAsync($"{CreateKey()},{CreateKey()},{CreateKey()}");
    }

    private static Task AssertThrowsAsync(string publicKeys) =>
        Assert.ThrowsAsync<InvalidOperationException>(() => GetAsync(publicKeys));

    private static async Task<Client?> GetAsync(string publicKeys,
        bool enabled = true, string identifier = PartnerClientProvider.ClientId)
    {
        var settings = Substitute.For<IOptionsMonitor<PartnerSettings>>();
        settings.CurrentValue.Returns(new PartnerSettings { Enabled = enabled, PublicKeys = publicKeys });
        return await new PartnerClientProvider(settings).GetAsync(identifier);
    }

    private static string CreateKey(ECCurve? curve = null)
    {
        using var key = ECDsa.Create(curve ?? ECCurve.NamedCurves.nistP256);
        return Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
    }
}
