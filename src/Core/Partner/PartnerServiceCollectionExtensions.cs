using Bit.Core.Partner.Commands;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Services;
using Bit.Core.Tokens;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Bit.Core.Partner;

public static class PartnerServiceCollectionExtensions
{
    /// <summary>
    /// Adds what the customer portal connection needs.
    /// </summary>
    public static IServiceCollection AddPartnerServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PartnerSettings>(configuration.GetSection("globalSettings:partner"));
        services.TryAddSingleton<PartnerBusinessLock>();
        services.TryAddSingleton<IDataProtectorTokenFactory<PartnerEmailChangeTokenable>>(provider =>
            new DataProtectorTokenFactory<PartnerEmailChangeTokenable>(
                PartnerEmailChangeTokenable.ClearTextPrefix,
                PartnerEmailChangeTokenable.DataProtectorPurpose,
                provider.GetDataProtectionProvider(),
                provider.GetRequiredService<ILogger<DataProtectorTokenFactory<PartnerEmailChangeTokenable>>>()));
        services.TryAddSingleton<IDataProtectorTokenFactory<PartnerFamilyTokenable>>(provider =>
            new DataProtectorTokenFactory<PartnerFamilyTokenable>(
                PartnerFamilyTokenable.ClearTextPrefix,
                PartnerFamilyTokenable.DataProtectorPurpose,
                provider.GetDataProtectionProvider(),
                provider.GetRequiredService<ILogger<DataProtectorTokenFactory<PartnerFamilyTokenable>>>()));
        services.TryAddScoped<IPartnerMailService, PartnerMailService>();
        services.TryAddScoped<IPartnerContextQuery, PartnerContextQuery>();
        services.TryAddScoped<IPartnerMemberQuery, PartnerMemberQuery>();
        services.TryAddScoped<IApplyPartnerMemberCommand, ApplyPartnerMemberCommand>();
        services.TryAddScoped<ISavePartnerMemberCommand, SavePartnerMemberCommand>();
        services.TryAddScoped<IPartnerBusinessDetailsQuery, PartnerBusinessDetailsQuery>();
        services.TryAddScoped<IInvitePartnerFirstOwnerCommand, InvitePartnerFirstOwnerCommand>();
        services.TryAddScoped<ICheckPartnerDomainsCommand, CheckPartnerDomainsCommand>();
        services.TryAddScoped<IPartnerWaitingDomainsQuery, PartnerWaitingDomainsQuery>();
        services.TryAddScoped<IConfirmPartnerDomainCommand, ConfirmPartnerDomainCommand>();
        services.TryAddScoped<IApplyPartnerBusinessCommand, ApplyPartnerBusinessCommand>();
        services.TryAddScoped<ISavePartnerBusinessCommand, SavePartnerBusinessCommand>();
        services.TryAddScoped<IPartnerApprovalCode, PartnerApprovalCode>();
        services.TryAddScoped<IPartnerRequestsQuery, PartnerRequestsQuery>();
        services.TryAddScoped<IApprovePartnerRequestsCommand, ApprovePartnerRequestsCommand>();
        services.TryAddScoped<IPartnerWaitingRequestsQuery, PartnerWaitingRequestsQuery>();
        services.TryAddScoped<IApprovePartnerRequestByHandCommand, ApprovePartnerRequestByHandCommand>();
        services.TryAddScoped<IAnswerPartnerRequestsCommand, AnswerPartnerRequestsCommand>();
        services.TryAddScoped<IShowPartnerSharedVaultCommand, ShowPartnerSharedVaultCommand>();
        services.TryAddScoped<IChangePartnerWorkEmailCommand, ChangePartnerWorkEmailCommand>();
        services.TryAddScoped<IInvitePartnerFamilyCommand, InvitePartnerFamilyCommand>();
        services.TryAddScoped<IClaimPartnerFamilyCommand, ClaimPartnerFamilyCommand>();
        services.TryAddScoped<ISetPartnerFamilyTermsCommand, SetPartnerFamilyTermsCommand>();
        services.TryAddScoped<ISyncPartnerFamiliesCommand, SyncPartnerFamiliesCommand>();
        services.TryAddScoped<ISyncPartnerBusinessesCommand, SyncPartnerBusinessesCommand>();
        services.TryAddScoped<IDeliverPartnerEventsCommand, DeliverPartnerEventsCommand>();
        services.AddHttpClient(DeliverPartnerEventsCommand.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services;
    }
}
