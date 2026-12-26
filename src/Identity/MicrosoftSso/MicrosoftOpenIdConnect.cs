using System.Security.Claims;
using Bit.Core.Auth.Identity;
using Bit.Core.Auth.IdentityServer;
using Bit.Core.Auth.MicrosoftSso;
using Bit.Core.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Validators;

namespace Bit.Identity.MicrosoftSso;

/// <summary>
/// Sends people to Microsoft to sign in, and checks what comes back.
/// </summary>
public static class MicrosoftOpenIdConnect
{
    /// <summary>
    /// The address that Microsoft returns people to. It is registered with Microsoft, so do not change it.
    /// </summary>
    public const string CallbackPath = "/signin-microsoft";

    /// <summary>
    /// Accepts work and school accounts of every tenant, but no personal accounts. <see cref="IMicrosoftSignInCommand"/>
    /// then only accepts the tenant of the organization.
    /// </summary>
    public const string Authority = "https://login.microsoftonline.com/organizations/v2.0";

    /// <summary>
    /// Adds the scheme when this server has an app registration. The scheme cannot exist without one: ASP.NET Core checks
    /// it on every request.
    /// </summary>
    public static AuthenticationBuilder AddMicrosoftSso(this AuthenticationBuilder builder, GlobalSettings globalSettings)
    {
        if (!globalSettings.MicrosoftSso.IsConfigured)
        {
            return builder;
        }

        return builder.AddOpenIdConnect(AuthenticationSchemes.IdentitySsoOidc, "Microsoft", options =>
        {
            options.Authority = Authority;
            options.ClientId = globalSettings.MicrosoftSso.ClientId;
            options.ClientSecret = globalSettings.MicrosoftSso.ClientSecret;
            options.CallbackPath = CallbackPath;
            options.SignInScheme = AuthenticationSchemes.IdentityExternalCookie;

            // The code goes through the browser, but the ID token comes straight from Microsoft
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.ResponseMode = OpenIdConnectResponseMode.FormPost;
            options.UsePkce = true;

            // Only who the person is. No access to any of their Microsoft data.
            options.Scope.Clear();
            options.Scope.Add(OpenIdConnectScope.OpenId);
            options.Scope.Add("profile");
            options.Scope.Add(OpenIdConnectScope.Email);
            options.GetClaimsFromUserInfoEndpoint = false;
            options.SaveTokens = false;

            // People share computers, and many have more than one Microsoft account
            options.Prompt = OpenIdConnectPrompt.SelectAccount;

            options.MapInboundClaims = false;
            options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
            options.TokenValidationParameters.IssuerValidator = ValidateIssuer;
            options.TokenValidationParameters.EnableAadSigningKeyIssuerValidation();

            // Microsoft posts to the callback from another site, so browsers only send these cookies when marked Secure
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;

            options.Events.OnRemoteFailure = context =>
            {
                // Do not log or show the message: it can hold text from the request
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(typeof(MicrosoftOpenIdConnect).FullName!)
                    .LogWarning("Sign in with Microsoft failed with {ErrorType}.", context.Failure?.GetType().Name);
                context.Response.Redirect(
                    $"{context.Request.PathBase}/sso/Failed?reason={MicrosoftSignInError.MicrosoftFailed}");
                context.HandleResponse();
                return Task.CompletedTask;
            };
        });
    }

    /// <summary>
    /// Reads who signed in from the claims of a checked ID token. Returns null when Microsoft left out who it is.
    /// </summary>
    public static MicrosoftIdentity? ReadIdentity(ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirst(MicrosoftClaimTypes.TenantId)?.Value, out var tenantId) ||
            !Guid.TryParse(principal.FindFirst(MicrosoftClaimTypes.ObjectId)?.Value, out var objectId))
        {
            return null;
        }

        var emails = new List<string>();
        if (principal.FindFirst(MicrosoftClaimTypes.PreferredUsername)?.Value is { Length: > 0 } username)
        {
            emails.Add(username);
        }
        // Administrators can type any address here. Microsoft says separately if the tenant owns the domain.
        if (principal.FindFirst(MicrosoftClaimTypes.EmailDomainOwnerVerified)?.Value is "1" or "true" or "True" &&
            principal.FindFirst(JwtClaimTypes.Email)?.Value is { Length: > 0 } email)
        {
            emails.Add(email);
        }

        var isMember = principal.FindFirst(MicrosoftClaimTypes.AccountStatus)?.Value == MicrosoftClaimTypes.Member;
        return new MicrosoftIdentity(tenantId, objectId, isMember, emails);
    }

    /// <summary>
    /// Every tenant has its own issuer, so the configuration document only has a template. The issuer must be the one of
    /// the tenant that the token names.
    /// </summary>
    private static string ValidateIssuer(string issuer, SecurityToken token, TokenValidationParameters parameters)
    {
        if (token is JsonWebToken jwt &&
            jwt.TryGetPayloadValue<string>(MicrosoftClaimTypes.TenantId, out var claim) &&
            Guid.TryParse(claim, out var tenantId) &&
            issuer == $"https://login.microsoftonline.com/{tenantId:D}/v2.0")
        {
            return issuer;
        }

        throw new SecurityTokenInvalidIssuerException("The issuer does not match the tenant.") { InvalidIssuer = issuer };
    }
}
