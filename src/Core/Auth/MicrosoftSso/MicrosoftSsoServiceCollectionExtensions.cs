using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bit.Core.Auth.MicrosoftSso;

public static class MicrosoftSsoServiceCollectionExtensions
{
    public static IServiceCollection AddMicrosoftSsoServices(this IServiceCollection services)
    {
        services.TryAddScoped<IMicrosoftSsoOrganizationQuery, MicrosoftSsoOrganizationQuery>();
        services.TryAddScoped<IMicrosoftSignInCommand, MicrosoftSignInCommand>();
        services.TryAddScoped<IUpdateMicrosoftSsoCommand, UpdateMicrosoftSsoCommand>();
        return services;
    }
}
