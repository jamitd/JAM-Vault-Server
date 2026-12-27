using System.Data;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Billing.Repositories;

public class AccountInvitationRepository(GlobalSettings globalSettings)
    : Repository<AccountInvitation, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IAccountInvitationRepository
{
    public async Task<AccountInvitation?> GetByEmailAsync(string email)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<AccountInvitation>(
            "[dbo].[AccountInvitation_ReadByEmail]",
            new { Email = email },
            commandType: CommandType.StoredProcedure);
    }
}
