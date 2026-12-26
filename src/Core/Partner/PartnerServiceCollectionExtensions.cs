using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Queries;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bit.Core.Partner;

public static class PartnerServiceCollectionExtensions
{
    /// <summary>
    /// Adds what the customer portal connection needs.
    /// </summary>
    public static IServiceCollection AddPartnerServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PartnerSettings>(configuration.GetSection("globalSettings:partner"));
        services.TryAddScoped<IPartnerBusinessDetailsQuery, PartnerBusinessDetailsQuery>();
        services.TryAddScoped<IInvitePartnerFirstOwnerCommand, InvitePartnerFirstOwnerCommand>();
        services.TryAddScoped<ICheckPartnerDomainsCommand, CheckPartnerDomainsCommand>();
        services.TryAddScoped<IPartnerWaitingDomainsQuery, PartnerWaitingDomainsQuery>();
        services.TryAddScoped<IConfirmPartnerDomainCommand, ConfirmPartnerDomainCommand>();
        services.TryAddScoped<ISavePartnerBusinessCommand, SavePartnerBusinessCommand>();
        return services;
    }
}
