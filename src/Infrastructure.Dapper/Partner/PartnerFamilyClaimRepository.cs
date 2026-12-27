using System.Data;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Partner;

public class PartnerFamilyClaimRepository(GlobalSettings globalSettings)
    : Repository<PartnerFamilyClaim, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IPartnerFamilyClaimRepository
{
    public async Task<PartnerFamilyClaim?> GetByOrganizationIdAsync(Guid organizationId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<PartnerFamilyClaim>(
            "[dbo].[PartnerFamilyClaim_ReadByOrganizationId]",
            new { OrganizationId = organizationId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<PartnerFamilyClaim>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<PartnerFamilyClaim>(
            "[dbo].[PartnerFamilyClaim_ReadManyByPartnerBusinessId]",
            new { PartnerBusinessId = partnerBusinessId },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
