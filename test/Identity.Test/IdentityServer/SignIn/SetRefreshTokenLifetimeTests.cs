using Bit.Identity.IdentityServer.Protocol;
using Bit.Identity.IdentityServer.SignIn;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.SignIn;

public class SetRefreshTokenLifetimeTests
{
    private static readonly DateTimeOffset _created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    // Absolute: use does not matter.
    [InlineData(TokenExpiration.Absolute, 100, 1000, 0, 1000)]
    [InlineData(TokenExpiration.Absolute, 100, 1000, 500, 1000)]
    // Sliding: counts from the last use.
    [InlineData(TokenExpiration.Sliding, 100, 0, 0, 100)]
    [InlineData(TokenExpiration.Sliding, 100, 0, 5000, 5100)]
    // Sliding with a limit: never past the limit.
    [InlineData(TokenExpiration.Sliding, 100, 1000, 500, 600)]
    [InlineData(TokenExpiration.Sliding, 100, 1000, 950, 1000)]
    public void GetExpiration_FollowsTheClient(TokenExpiration expiration, int sliding, int absolute,
        int secondsSinceSignIn, int expectedSeconds)
    {
        var client = new Client
        {
            RefreshTokenExpiration = expiration,
            SlidingRefreshTokenLifetime = sliding,
            AbsoluteRefreshTokenLifetime = absolute,
        };

        var actual = SetRefreshTokenLifetime.GetExpiration(client, _created, _created.AddSeconds(secondsSinceSignIn));

        Assert.Equal(_created.AddSeconds(expectedSeconds), actual);
    }
}
