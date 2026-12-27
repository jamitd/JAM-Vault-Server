using System.Data;
using Bit.Core.Platform.AdminActivity;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Platform.Repositories;

public class AdminActivityRepository(GlobalSettings globalSettings)
    : BaseRepository(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IAdminActivityRepository
{
    public async Task CreateAsync(AdminActivity activity)
    {
        await using var connection = new SqlConnection(ConnectionString);

        await connection.ExecuteAsync(
            "[dbo].[AdminActivity_Create]",
            activity,
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<AdminActivity>> GetManyAsync(Guid? targetId, int skip, int take)
    {
        await using var connection = new SqlConnection(ReadOnlyConnectionString);

        var results = await connection.QueryAsync<AdminActivity>(
            "[dbo].[AdminActivity_ReadMany]",
            new { TargetId = targetId, Skip = skip, Take = take },
            commandType: CommandType.StoredProcedure);

        return results.ToList();
    }
}
