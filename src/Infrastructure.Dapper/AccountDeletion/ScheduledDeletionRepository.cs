using System.Data;
using Bit.Core.AccountDeletion.Entities;
using Bit.Core.AccountDeletion.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.AccountDeletion;

public class ScheduledDeletionRepository(GlobalSettings globalSettings)
    : Repository<ScheduledDeletion, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IScheduledDeletionRepository
{
    public async Task<ICollection<ScheduledDeletion>> GetManyAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<ScheduledDeletion>(
            "[dbo].[ScheduledDeletion_ReadMany]",
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
