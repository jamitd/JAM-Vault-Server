using Bit.Core.AccountDeletion.Commands;
using Bit.Core.AccountDeletion.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bit.Core.AccountDeletion;

public static class AccountDeletionServiceCollectionExtensions
{
    /// <summary>
    /// Adds what deleting unused accounts needs. It relies on the services for the customer portal connection.
    /// </summary>
    public static IServiceCollection AddAccountDeletionServices(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AccountDeletionSettings>(configuration.GetSection("globalSettings:accountDeletion"));
        services.TryAddScoped<IAccountDeletionMailService, AccountDeletionMailService>();
        services.TryAddScoped<IDeleteUnusedAccountCommand, DeleteUnusedAccountCommand>();
        services.TryAddScoped<IDeleteDueAccountsCommand, DeleteDueAccountsCommand>();
        return services;
    }
}
