using Bit.Identity.IdentityServer.Protocol;
using Bit.Identity.IdentityServer.SignIn;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.SignIn;

public class ScopeParserTests
{
    private static readonly Client _client = new() { AllowedScopes = ["api", "api.push"], AllowOfflineAccess = true };

    [Fact]
    public void TryParse_AllowedScopes_AreSortedWithoutRepeats()
    {
        Assert.True(ScopeParser.TryParse("offline_access  api.push api api", _client, true, out var scopes));
        Assert.Equal(new[] { "api", "api.push", "offline_access" }, scopes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("internal")]
    [InlineData("api internal")]
    [InlineData("API")]
    [InlineData("api\tapi.push")]
    public void TryParse_EmptyOrNotAllowed_IsRefused(string? scope)
    {
        Assert.False(ScopeParser.TryParse(scope, _client, true, out _));
    }

    [Fact]
    public void TryParse_TooLong_IsRefused()
    {
        var scope = string.Join(' ', Enumerable.Repeat("api", InputLimits.Scope));

        Assert.False(ScopeParser.TryParse(scope, _client, true, out _));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void TryParse_OfflineAccess_NeedsBothTheClientAndTheRequestToAllowIt(bool client, bool request, bool expected)
    {
        var sut = new Client { AllowedScopes = ["api"], AllowOfflineAccess = client };

        Assert.Equal(expected, ScopeParser.TryParse("api offline_access", sut, request, out _));
    }

    [Theory]
    [InlineData(true, new[] { "api", "api.push", "offline_access" })]
    [InlineData(false, new[] { "api", "api.push" })]
    public void GetAll_ReturnsWhatTheClientMayAskFor(bool allowOfflineAccess, string[] expected)
    {
        Assert.Equal(expected, ScopeParser.GetAll(_client, allowOfflineAccess));
    }
}
