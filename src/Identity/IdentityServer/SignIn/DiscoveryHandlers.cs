using Bit.Core.Settings;
using Bit.SharedWeb.Certificates;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Publishes the public half of every signing key: the active one, and those that are staged or retired.
/// </summary>
internal sealed class PublishSigningKeys(SigningKeySet keys) : IOpenIddictServerHandler<HandleJsonWebKeySetRequestContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<HandleJsonWebKeySetRequestContext>()
        .UseSingletonHandler<PublishSigningKeys>()
        .SetOrder(int.MinValue + 100_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public ValueTask HandleAsync(HandleJsonWebKeySetRequestContext context)
    {
        context.Keys.AddRange(keys.Published.Select(key => key.ToPublicJsonWebKey()));
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Points browsers to the public address of the authorize endpoint, and the other services to the internal address of
/// the rest.
/// </summary>
internal sealed class SetConfigurationAddresses(GlobalSettings globalSettings)
    : IOpenIddictServerHandler<ApplyConfigurationResponseContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ApplyConfigurationResponseContext>()
        .UseSingletonHandler<SetConfigurationAddresses>()
        .SetOrder(int.MinValue + 100_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public ValueTask HandleAsync(ApplyConfigurationResponseContext context)
    {
        if (!string.IsNullOrEmpty(context.Error))
        {
            return ValueTask.CompletedTask;
        }

        context.Response.SetParameter(Metadata.Issuer, IssuerFormat.WithoutTrailingSlash(context.Options.Issuer!));
        Move(Metadata.AuthorizationEndpoint, globalSettings.BaseServiceUri.Identity);
        Move(Metadata.TokenEndpoint, globalSettings.BaseServiceUri.InternalIdentity);
        Move(Metadata.JwksUri, globalSettings.BaseServiceUri.InternalIdentity);
        return ValueTask.CompletedTask;

        void Move(string name, string serviceUri)
        {
            var path = new Uri((string)context.Response[name]!).LocalPath;
            context.Response.SetParameter(name, serviceUri + path);
        }
    }
}
