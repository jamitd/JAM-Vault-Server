using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Bit.Admin.Auth.TwoStep;

/// <summary>
/// Makes every page that needs a signed-in admin need both steps.
/// </summary>
public static class TwoStepPolicy
{
    public const string ClaimType = "amr";
    public const string ClaimValue = "mfa";

    public static bool IsSatisfiedBy(ClaimsPrincipal user) => user.HasClaim(ClaimType, ClaimValue);

    public static IServiceCollection AddAdminTwoStep(this IServiceCollection services)
    {
        services.AddScoped<IAdminTwoStepService, AdminTwoStepService>();
        services.AddAuthorizationBuilder().SetDefaultPolicy(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim(ClaimType, ClaimValue)
            .Build());

        services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, options =>
        {
            options.ExpireTimeSpan = TwoStepSession.Lifetime;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
        });

        // The periodic check of the admin list builds a new principal, which would lose the claim.
        services.Configure<SecurityStampValidatorOptions>(options =>
        {
            options.OnRefreshingPrincipal = context =>
            {
                if (context.CurrentPrincipal is not null && IsSatisfiedBy(context.CurrentPrincipal))
                {
                    context.NewPrincipal?.Identities.First().AddClaim(new Claim(ClaimType, ClaimValue));
                }

                return Task.CompletedTask;
            };
        });

        return services;
    }
}
