using System.Data;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Partner;

public class PartnerEventRepository(GlobalSettings globalSettings)
    : Repository<PartnerEvent, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IPartnerEventRepository
{
    public async Task<ICollection<PartnerEvent>> GetManyDueAsync(DateTime now, int limit)
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<PartnerEvent>(
            "[dbo].[PartnerEvent_ReadManyDue]",
            new { Now = now, Limit = limit },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
