using System.Data;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Auth.Repositories;

public class AdminTwoStepRepository(GlobalSettings globalSettings)
    : Repository<AdminTwoStep, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IAdminTwoStepRepository
{
    public async Task<AdminTwoStep?> GetByEmailAsync(string email)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<AdminTwoStep>(
            "[dbo].[AdminTwoStep_ReadByEmail]",
            new { Email = email },
            commandType: CommandType.StoredProcedure);
    }
}
