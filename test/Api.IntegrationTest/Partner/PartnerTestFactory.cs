using System.Security.Claims;
using System.Text.Encodings.Web;
using Bit.Api.IntegrationTest.Factories;
using Bit.Core.Auth.Identity;
using Bit.Core.Auth.IdentityServer;
using Bit.Core.Models.Mail;
using Bit.Core.Platform.Mail.Delivery;
using Bit.Core.Services;
using Bit.IntegrationTestCommon.Factories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Bit.Api.IntegrationTest.Partner;

/// <summary>
/// An API host that the customer portal can call. A request signs in by naming its scope in a header.
/// </summary>
public class PartnerTestFactory : ApiApplicationFactory
{
    public const string ScopeHeader = "X-Test-Scope";
    public const string UserHeader = "X-Test-User";
    private const string _scheme = "PartnerTest";

    public IDnsResolverService Dns { get; } = Substitute.For<IDnsResolverService>();
    public List<MailMessage> Mail { get; } = [];

    public PartnerTestFactory()
    {
        UpdateConfiguration("globalSettings:partner:enabled", "true");
        UpdateConfiguration("globalSettings:partner:allowedIpAddresses", $"9.9.9.9, {FactoryConstants.WhitelistedIp}");
        UpdateConfiguration("globalSettings:partner:eventsUrl", "https://portal.example/events");

        var delivery = Substitute.For<IMailDeliveryService>();
        delivery.SendEmailAsync(Arg.Do<MailMessage>(Mail.Add)).Returns(Task.CompletedTask);

        ConfigureServices(services =>
        {
            services.RemoveAll<IDnsResolverService>();
            services.AddSingleton(Dns);
            services.RemoveAll<IMailDeliveryService>();
            services.AddSingleton(delivery);
            services.AddAuthentication(options =>
            {
                options.DefaultScheme = _scheme;
                options.DefaultAuthenticateScheme = _scheme;
                options.DefaultChallengeScheme = _scheme;
            }).AddScheme<AuthenticationSchemeOptions, ScopeHeaderHandler>(_scheme, null);
        });
    }

    public HttpClient CreatePartnerClient(string? scope = ApiScopes.ApiPartner)
    {
        var client = CreateClient();
        if (scope is not null)
        {
            client.DefaultRequestHeaders.Add(ScopeHeader, scope);
        }

        return client;
    }

    /// <summary>A client that is signed in to JAM Vault as an ordinary user.</summary>
    public HttpClient CreateUserClient(Guid userId)
    {
        var client = CreatePartnerClient(ApiScopes.Api);
        client.DefaultRequestHeaders.Add(UserHeader, userId.ToString());
        return client;
    }

    private sealed class ScopeHeaderHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(ScopeHeader, out var scope))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim(JwtClaimTypes.Scope, scope.ToString())], _scheme);
            if (Request.Headers.TryGetValue(UserHeader, out var userId))
            {
                identity.AddClaim(new Claim(JwtClaimTypes.Subject, userId.ToString()));
                identity.AddClaim(new Claim(JwtClaimTypes.AuthenticationMethod, "Application"));
            }

            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), _scheme)));
        }
    }
}
