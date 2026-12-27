using System.Security.Cryptography;
using Bit.Core.Auth.Identity;
using Bit.Core.Auth.IdentityServer;
using Bit.Core.Auth.Repositories;
using Bit.Core.Settings;
using Bit.Core.Utilities;
using Bit.Identity.IdentityServer.Enums;
using Bit.SharedWeb.Certificates;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Bit.Identity.IdentityServer.SignIn;

public static class SignInServiceCollectionExtensions
{
    private const int UnusedEncryptionKeyLengthInBytes = 32;

    private static readonly TimeSpan _authorizationCodeLifetime = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Adds the sign-in service: OpenIddict for the protocol and the signatures, and our own handlers for everything
    /// that depends on this server's clients, users and grants.
    /// </summary>
    /// <remarks>
    /// OpenIddict runs in what it calls degraded mode, because clients and grants stay in the tables they are in. It
    /// then leaves these checks to us: the client and its secret, the redirect address of an authorization request, the
    /// scopes, and whether a grant still exists.
    /// </remarks>
    public static IServiceCollection AddSignInService(this IServiceCollection services, IWebHostEnvironment environment,
        GlobalSettings globalSettings)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<AccessTokenClaimsFactory>();
        services.TryAddSingleton<ClientAssertionValidator>();
        services.TryAddScoped<IAuthorizationRequestValidator, AuthorizationRequestValidator>();
        services.TryAddScoped(provider => new SignInGrantStore(
            CoreHelpers.SettingHasValue(globalSettings.IdentityServer.CosmosConnectionString)
                ? provider.GetRequiredKeyedService<IGrantRepository>("cosmos")
                : provider.GetRequiredService<IGrantRepository>(),
            provider.GetRequiredService<IDataProtectionProvider>(),
            provider.GetRequiredService<TimeProvider>()));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IPostConfigureOptions<LoggerFilterOptions>, SignInLogFilter>());

        AddLoginCookie(services, environment);

        services.AddOpenIddict().AddServer(options =>
        {
            options.EnableDegradedMode();

            var identityUri = new Uri(globalSettings.BaseServiceUri.InternalIdentity);
            options.SetIssuer(new Uri($"{identityUri.Scheme}://{identityUri.Host}"));
            options.SetConfigurationEndpointUris(ToRelative(SignInEndpoints.Configuration));
            options.SetJsonWebKeySetEndpointUris(ToRelative(SignInEndpoints.SigningKeys));
            options.SetAuthorizationEndpointUris(
                ToRelative(SignInEndpoints.Authorize), ToRelative(SignInEndpoints.AuthorizeCallback));
            options.SetTokenEndpointUris(ToRelative(SignInEndpoints.Token));

            options.AllowPasswordFlow();
            options.AllowClientCredentialsFlow();
            options.AllowRefreshTokenFlow();
            options.AllowAuthorizationCodeFlow().RequireProofKeyForCodeExchange();
            options.Configure(server =>
            {
                server.CodeChallengeMethods.Clear();
                server.CodeChallengeMethods.Add(OidcConstants.CodeChallengeMethods.Sha256);
                // ClientAssertionValidator checks the only client that signs in with a key, so OpenIddict offers it to
                // nobody. No client gets an identity token.
                server.ClientAuthenticationMethods.Remove(ClientAuthenticationMethods.PrivateKeyJwt);
                server.ClientAssertionTypes.Clear();
                server.Scopes.Remove(Scopes.OpenId);
            });
            options.AllowCustomFlow(CustomGrantTypes.WebAuthn);
            options.AllowCustomFlow(CustomGrantTypes.SendAccess);
            options.RegisterScopes([.. ApiScopes.All]);
            options.SetAuthorizationCodeLifetime(_authorizationCodeLifetime);

            // The API reads access tokens itself, so they are signed but not encrypted. Grants never leave this server
            // and are encrypted with Data Protection. The key below is only there because OpenIddict insists on one.
            options.DisableAccessTokenEncryption();
            options.AddEncryptionKey(
                new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(UnusedEncryptionKeyLengthInBytes)));
            options.UseDataProtection().PreferDefaultAccessTokenFormat();

            // A proxy in front of this service handles TLS.
            options.UseAspNetCore().DisableTransportSecurityRequirement();

            ReplaceHandlers(options);
        });
        services.AddOptions<OpenIddictServerOptions>().Configure<SigningKeySet>((options, keys) =>
            options.SigningCredentials.Add(keys.Active));

        return services;
    }

    private static string ToRelative(string path) => path.TrimStart('/');

    private static void AddLoginCookie(IServiceCollection services, IWebHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            services.Configure<ExternalLoginCookieOptions>(options => options.SameSite = SameSiteMode.Unspecified);
        }

        services.AddAuthentication(AuthenticationSchemes.IdentityLoginCookie)
            .AddCookie(AuthenticationSchemes.IdentityLoginCookie);
        services.AddOptions<CookieAuthenticationOptions>(AuthenticationSchemes.IdentityLoginCookie)
            .Configure<IOptions<ExternalLoginCookieOptions>>((cookie, external) =>
            {
                cookie.Cookie.Name = AuthenticationSchemes.IdentityLoginCookie;
                cookie.Cookie.IsEssential = true;
                cookie.Cookie.SameSite = external.Value.SameSite;
                cookie.SlidingExpiration = false;
            });
    }

    private static void ReplaceHandlers(OpenIddictServerBuilder options)
    {
        // Our own validation replaces these. They would look for the parameters that ReadTokenRequest takes out.
        options.RemoveEventHandler(
            OpenIddictServerHandlers.Exchange.ValidateClientCredentialsParameters.Descriptor);
        options.RemoveEventHandler(
            OpenIddictServerHandlers.Exchange.ValidateResourceOwnerCredentialsParameters.Descriptor);
        options.RemoveEventHandler(OpenIddictServerHandlers.Exchange.ValidateGrantedScopes.Descriptor);
        // AuthenticateTokenRequest takes over from the redeemed grant what belongs in the new tokens.
        options.RemoveEventHandler(OpenIddictServerHandlers.RestoreInternalClaims.Descriptor);
        options.RemoveEventHandler(OpenIddictServerHandlers.Discovery.AttachSigningKeys.Descriptor);

        options.AddEventHandler(ReadTokenRequest.Descriptor);
        options.AddEventHandler(ValidateTokenRequest.Descriptor);
        options.AddEventHandler(LoadGrant.Descriptor);
        options.AddEventHandler(AuthenticateTokenRequest.Descriptor);
        options.AddEventHandler(SetRefreshTokenLifetime.Descriptor);
        options.AddEventHandler(WriteAccessToken.Descriptor);
        options.AddEventHandler(StoreGrant.Descriptor);
        options.AddEventHandler(WriteTokenResponse.Descriptor);
        options.AddEventHandler(ValidateAuthorizationRequest.Descriptor);
        options.AddEventHandler(HandleAuthorizationRequest.Descriptor);
        options.AddEventHandler(SetAuthorizationResponseIssuer.Descriptor);
        options.AddEventHandler(PublishSigningKeys.Descriptor);
        options.AddEventHandler(SetConfigurationAddresses.Descriptor);
    }
}
