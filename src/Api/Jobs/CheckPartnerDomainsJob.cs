using Bit.Core.Jobs;
using Bit.Core.Partner;
using Bit.Core.Partner.Commands;
using Microsoft.Extensions.Options;
using Quartz;

namespace Bit.Api.Jobs;

/// <summary>
/// Verifies the domains of businesses that the customer portal has added.
/// </summary>
public class CheckPartnerDomainsJob(
    IServiceScopeFactory serviceScopeFactory,
    IOptions<PartnerSettings> settings,
    ILogger<CheckPartnerDomainsJob> logger) : BaseJob(logger)
{
    protected override async Task ExecuteJobAsync(IJobExecutionContext context)
    {
        if (!settings.Value.Enabled)
        {
            return;
        }

        using var scope = serviceScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICheckPartnerDomainsCommand>().CheckAllAsync();
    }
}
