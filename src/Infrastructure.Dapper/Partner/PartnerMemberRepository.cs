using System.Data;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Partner;

public class PartnerMemberRepository(GlobalSettings globalSettings)
    : Repository<PartnerMember, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IPartnerMemberRepository
{
    public async Task<PartnerMember?> GetByExternalIdAsync(Guid partnerBusinessId, string externalId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<PartnerMember>(
            "[dbo].[PartnerMember_ReadByExternalId]",
            new { PartnerBusinessId = partnerBusinessId, ExternalId = externalId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<PartnerMember>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<PartnerMember>(
            "[dbo].[PartnerMember_ReadManyByPartnerBusinessId]",
            new { PartnerBusinessId = partnerBusinessId },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
