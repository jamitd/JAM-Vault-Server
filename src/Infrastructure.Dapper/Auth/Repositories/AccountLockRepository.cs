using System.Data;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Auth.Repositories;

public class AccountLockRepository(GlobalSettings globalSettings)
    : Repository<AccountLock, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IAccountLockRepository
{
    public async Task<AccountLock?> GetByUserIdAsync(Guid userId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<AccountLock>(
            "[dbo].[AccountLock_ReadByUserId]",
            new { UserId = userId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<AccountLock>> GetManyDueAsync(DateTime now)
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<AccountLock>(
            "[dbo].[AccountLock_ReadManyDue]",
            new { Now = now },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
