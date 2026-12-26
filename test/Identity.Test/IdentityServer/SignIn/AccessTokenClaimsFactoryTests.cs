using System.Security.Claims;
using Bit.Identity.IdentityServer.Protocol;
using Bit.Identity.IdentityServer.SignIn;
using NSubstitute;
using Xunit;

#nullable enable

namespace Bit.Identity.Test.IdentityServer.SignIn;

public class AccessTokenClaimsFactoryTests
{
    private readonly IProfileService _profileService = Substitute.For<IProfileService>();
    private readonly AccessTokenClaimsFactory _sut;

    public AccessTokenClaimsFactoryTests() => _sut = new AccessTokenClaimsFactory(_profileService);

    [Fact]
    public async Task CreateAsync_User_TakesTheRestFromTheProfileService()
    {
        IssueFromProfile(new Claim("email", "user@example.com"));
        var request = CreateRequest([new Claim("sub", "user-id"), new Claim("amr", "Application"),
            new Claim("not-for-the-token", "value")]);

        var claims = await _sut.CreateAsync(request, ["api", "offline_access"], CancellationToken.None);

        Assert.Equal(
            [
                ("client_id", "web"), ("scope", "api"), ("scope", "offline_access"), ("sub", "user-id"),
                ("amr", "Application"), ("email", "user@example.com"),
            ],
            claims.Select(claim => (claim.Type, claim.Value)));
    }

    [Theory]
    [InlineData("sub")]
    [InlineData("amr")]
    [InlineData("auth_time")]
    [InlineData("client_id")]
    [InlineData("scope")]
    [InlineData("iss")]
    [InlineData("aud")]
    [InlineData("exp")]
    [InlineData("nbf")]
    [InlineData("jti")]
    public async Task CreateAsync_ProfileServiceSetsAProtocolClaim_IsIgnored(string type)
    {
        IssueFromProfile(new Claim(type, "forged"));

        var claims = await _sut.CreateAsync(CreateRequest([new Claim("sub", "user-id")]), ["api"],
            CancellationToken.None);

        Assert.DoesNotContain(claims, claim => claim.Value == "forged");
    }

    [Fact]
    public async Task CreateAsync_NoUser_PrefixesClientClaimsAndSkipsTheProfileService()
    {
        var request = CreateRequest(null);
        request.ClientClaims = [new Claim("sub", "installation-id")];

        var claims = await _sut.CreateAsync(request, ["api.push"], CancellationToken.None);

        Assert.Equal([("client_id", "web"), ("scope", "api.push"), ("client_sub", "installation-id")],
            claims.Select(claim => (claim.Type, claim.Value)));
        await _profileService.DidNotReceiveWithAnyArgs().GetProfileDataAsync(default!, default);
    }

    [Theory]
    [InlineData("client_id")]
    [InlineData("scope")]
    [InlineData("exp")]
    public async Task CreateAsync_ClientClaimWithoutPrefixIsAProtocolClaim_IsIgnored(string type)
    {
        var request = CreateRequest(null);
        request.Client.ClientClaimsPrefix = "";
        request.ClientClaims = [new Claim(type, "forged")];

        var claims = await _sut.CreateAsync(request, ["api"], CancellationToken.None);

        Assert.DoesNotContain(claims, claim => claim.Value == "forged");
    }

    private void IssueFromProfile(params Claim[] claims) =>
        _profileService
            .When(service => service.GetProfileDataAsync(Arg.Any<ProfileDataRequestContext>(),
                Arg.Any<CancellationToken>()))
            .Do(call => call.Arg<ProfileDataRequestContext>().IssuedClaims.AddRange(claims));

    private static ValidatedTokenRequest CreateRequest(Claim[]? subject) => new()
    {
        ClientId = "web",
        Client = new Client { ClientId = "web" },
        Subject = subject is null ? null : new ClaimsPrincipal(new ClaimsIdentity(subject, "Test")),
    };
}
