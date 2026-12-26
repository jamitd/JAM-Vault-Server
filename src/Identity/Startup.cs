using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using AspNetCoreRateLimit;
using Bit.Core;
using Bit.Core.Auth.IdentityServer;
using Bit.Core.Billing.Extensions;
using Bit.Core.Context;
using Bit.Core.Partner;
using Bit.Core.SecretsManager.Repositories;
using Bit.Core.SecretsManager.Repositories.Noop;
using Bit.Core.Settings;
using Bit.Core.Utilities;
using Bit.Identity.MicrosoftSso;
using Bit.Identity.Utilities;
using Bit.SharedWeb.Certificates;
using Bit.SharedWeb.Swagger;
using Bit.SharedWeb.Utilities;
using Bit.Subscriptions.Organization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi;

namespace Bit.Identity;

public class Startup
{
    public Startup(IWebHostEnvironment env, IConfiguration configuration)
    {
        CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");
        Configuration = configuration;
        Environment = env;
    }

    public IConfiguration Configuration { get; private set; }
    public IWebHostEnvironment Environment { get; set; }

    public void ConfigureServices(IServiceCollection services)
    {
        // Options
        services.AddOptions();

        // Settings
        var globalSettings = services.AddGlobalSettingsServices(Configuration, Environment);
        services.Configure<PartnerSettings>(Configuration.GetSection("globalSettings:partner"));
        services.Configure<IpRateLimitOptions>(Configuration.GetSection("IpRateLimitOptions"));
        services.Configure<IpRateLimitPolicies>(Configuration.GetSection("IpRateLimitPolicies"));

        // Data Protection
        services.AddCustomDataProtectionServices(Environment, globalSettings);

        // Repositories
        services.AddDatabaseRepositories(globalSettings);
        services.AddTestPlayIdTracking(globalSettings);

        // Context
        services.AddScoped<ICurrentContext, CurrentContext>();
        services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();

        // Caching
        services.AddMemoryCache();
        services.AddDistributedCache(globalSettings);

        // Mvc
        services.AddMvc(config =>
        {
            config.Filters.Add(new ModelStateValidationFilterAttribute());
        });

        services.AddSwaggerGen(config =>
        {
            config.InitializeSwaggerFilters(Environment);

            config.SwaggerDoc("v1", new OpenApiInfo { Title = "JAM Vault Identity", Version = "v1" });
        });

        services.AddIpRateLimiting(globalSettings);

        // Cookies
        if (Environment.IsDevelopment())
        {
            services.Configure<CookiePolicyOptions>(options =>
            {
                options.MinimumSameSitePolicy = Microsoft.AspNetCore.Http.SameSiteMode.Unspecified;
                options.OnAppendCookie = ctx =>
                {
                    ctx.CookieOptions.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Unspecified;
                };
            });
        }

        JwtSecurityTokenHandler.DefaultMapInboundClaims = false;

        // Authentication
        services
            .AddDistributedIdentityServices()
            .AddAuthentication()
            .AddCookie(AuthenticationSchemes.IdentityExternalCookie)
            .AddMicrosoftSso(globalSettings);

        // Sign-in service
        services.AddCustomIdentityServerServices(Environment, globalSettings);

        // Identity
        services.AddCustomIdentityServices(globalSettings);

        // Services
        services.AddBaseServices(globalSettings);
        services.AddDefaultServices(globalSettings);
        services.AddCoreLocalizationServices();
        services.AddBillingOperations(Configuration);
        services.AddPrivilegedControlsSeatAutoscaling();

        // TODO: Remove when OrganizationUser methods are moved out of OrganizationService, this noop dependency should
        // TODO: no longer be required - see PM-1880
        services.AddScoped<IServiceAccountRepository, NoopServiceAccountRepository>();
    }

    public void Configure(
        IApplicationBuilder app,
        IWebHostEnvironment environment,
        GlobalSettings globalSettings,
        ILogger<Startup> logger,
        IEnumerable<CertificateSourceReport> certificateSourceReports)
    {
        // Add general security headers
        app.UseMiddleware<SecurityHeadersMiddleware>();

        if (globalSettings.SelfHosted)
        {
            app.UsePathBase("/identity");
            app.UseForwardedHeaders(globalSettings);
        }

        // Default Middleware
        app.UseDefaultMiddleware(environment, globalSettings);

        // Rate limiting. Must come after UseForwardedHeaders so that self-hosted servers count the real caller.
        app.UseMiddleware<CustomIpRateLimitMiddleware>();

        if (environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseDeveloperExceptionPage();
            app.UseCookiePolicy();
        }

        // Add localization
        app.UseCoreLocalization();

        // Add static files to the request pipeline.
        app.UseStaticFiles();

        // Add routing
        app.UseRouting();

        // Add Cors
        app.UseCors(policy => policy.SetIsOriginAllowed(o =>
                CoreHelpers.IsCorsOriginAllowed(o, globalSettings) ||

                // If development - allow requests from the Swagger UI so it can authorize
                (Environment.IsDevelopment() && o == globalSettings.BaseServiceUri.Api))
            .AllowAnyMethod().AllowAnyHeader().AllowCredentials());

        // Add current context
        app.UseMiddleware<CurrentContextMiddleware>();

        // Tag sign-in requests with http.route for traces and metrics
        app.UseMiddleware<IdentityServerRouteDiagnosticsMiddleware>();

        // The sign-in service answers its requests here
        app.UseAuthentication();

        // Requests the sign-in service passes on are not tagged with its routes
        app.Use(IdentityServerRouteDiagnosticsMiddleware.MarkUnhandled);

        // Gates endpoints carrying IFeatureMetadata; required in any app that
        // routes requests through endpoints tagged with [RequireFeature].
        app.UseFeatureFlagChecks();

        // Add Mvc stuff
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapDefaultControllerRoute();
            endpoints.MapVersionEndpoint();
        });

        // Log startup
        SharedWeb.Utilities.ServiceCollectionExtensions.LogCertificateSources(logger, certificateSourceReports,
            globalSettings);
        logger.LogInformation(Constants.BypassFiltersEventId, "{Project} started.", globalSettings.ProjectName);
    }
}
