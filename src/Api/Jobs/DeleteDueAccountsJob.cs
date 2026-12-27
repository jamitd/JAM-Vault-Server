using Bit.Core.AccountDeletion;
using Bit.Core.AccountDeletion.Commands;
using Bit.Core.Jobs;
using Microsoft.Extensions.Options;
using Quartz;

namespace Bit.Api.Jobs;

/// <summary>
/// Warns people whose account is about to be deleted, and deletes accounts that are due.
/// </summary>
[DisallowConcurrentExecution]
public class DeleteDueAccountsJob(
    IServiceScopeFactory serviceScopeFactory,
    IOptions<AccountDeletionSettings> settings,
    ILogger<DeleteDueAccountsJob> logger) : BaseJob(logger)
{
    protected override async Task ExecuteJobAsync(IJobExecutionContext context)
    {
        if (!settings.Value.Enabled)
        {
            return;
        }

        using var scope = serviceScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IDeleteDueAccountsCommand>().DeleteAsync();
    }
}
