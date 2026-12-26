using Bit.Core.Jobs;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Microsoft.Extensions.Options;
using Quartz;

namespace Bit.Api.Jobs;

/// <summary>
/// Keeps the businesses that the customer portal has added up to date, and tells the portal what has changed.
/// </summary>
[DisallowConcurrentExecution]
public class SyncPartnerBusinessesJob(
    IServiceScopeFactory serviceScopeFactory,
    IOptions<PartnerSettings> settings,
    ILogger<SyncPartnerBusinessesJob> logger) : BaseJob(logger)
{
    protected override async Task ExecuteJobAsync(IJobExecutionContext context)
    {
        if (!settings.Value.Enabled)
        {
            return;
        }

        using var scope = serviceScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISyncPartnerBusinessesCommand>().SyncAllAsync();
        await scope.ServiceProvider.GetRequiredService<IDeliverPartnerEventsCommand>().DeliverAsync();
    }
}
