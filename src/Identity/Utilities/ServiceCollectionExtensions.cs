using Bit.Core.Settings;
using Bit.Core.Tools.Models.Data;
using Bit.Core.Utilities;
using Bit.Identity.IdentityServer;
using Bit.Identity.IdentityServer.ClientProviders;
using Bit.Identity.IdentityServer.Protocol;
using Bit.Identity.IdentityServer.RequestValidators;
using Bit.Identity.IdentityServer.RequestValidators.SendAccess;
using Bit.Identity.IdentityServer.SignIn;
using Bit.SharedWeb.Utilities;

namespace Bit.Identity.Utilities;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCustomIdentityServerServices(this IServiceCollection services,
        IWebHostEnvironment env, GlobalSettings globalSettings)
    {
        ValidateAccessTokenLifetimeOverride(globalSettings);
        services.AddSingleton<StaticClientStore>();
        services.AddTransient<IUserDecryptionOptionsBuilder, UserDecryptionOptionsBuilder>();
        services.AddTransient<IDeviceValidator, DeviceValidator>();
        services.AddTransient<IClientVersionValidator, ClientVersionValidator>();
        services.AddTransient<ITwoFactorAuthenticationValidator, TwoFactorAuthenticationValidator>();
        services.AddTransient<ISsoRequestValidator, SsoRequestValidator>();
        services.AddTransient<ILoginApprovingClientTypes, LoginApprovingClientTypes>();
        services.AddTransient<ISendAuthenticationMethodValidator<ResourcePassword>, SendPasswordRequestValidator>();
        services.AddTransient<ISendAuthenticationMethodValidator<EmailOtp>, SendEmailOtpRequestValidator>();

        services.AddTransient<IClientStore, DynamicClientStore>();
        services.AddTransient<IProfileService, ProfileService>();
        services.AddTransient<IResourceOwnerPasswordValidator, ResourceOwnerPasswordValidator>();
        services.AddTransient<IExtensionGrantValidator, WebAuthnGrantValidator>();
        services.AddTransient<IExtensionGrantValidator, SendAccessGrantValidator>();
        services.AddTransient<ICustomTokenRequestValidator, CustomTokenRequestValidator>();
        services.AddIdentityServerCertificate(env, globalSettings);
        services.AddSignInService(env, globalSettings);

        if (!globalSettings.SelfHosted)
        {
            // Only cloud instances should be able to handle installations
            services.AddClientProvider<InstallationClientProvider>("installation");
        }

        if (globalSettings.SelfHosted && CoreHelpers.SettingHasValue(globalSettings.InternalIdentityKey))
        {
            services.AddClientProvider<InternalClientProvider>("internal");
        }

        services.AddClientProvider<PartnerClientProvider>(PartnerClientProvider.ClientId);
        services.AddClientProvider<UserClientProvider>("user");
        services.AddClientProvider<OrganizationClientProvider>("organization");
        services.AddClientProvider<SecretsManagerApiKeyProvider>(SecretsManagerApiKeyProvider.ApiKeyPrefix);
        services.AddClientProvider<PamAccessConnectorClientProvider>(
            PamAccessConnectorClientProvider.AccessConnectorPrefix);

        return services;
    }

    internal static void ValidateAccessTokenLifetimeOverride(GlobalSettings globalSettings)
    {
        var seconds = globalSettings.IdentityServer.AccessTokenLifetimeSeconds;
        if (seconds.HasValue && seconds.Value <= 0)
        {
            throw new InvalidOperationException(
                $"globalSettings:identityServer:accessTokenLifetimeSeconds must be greater than 0. Got {seconds.Value}.");
        }
    }
}
