using System.Data;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Partner;

public class PartnerBusinessRepository(GlobalSettings globalSettings)
    : Repository<PartnerBusiness, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IPartnerBusinessRepository
{
    public async Task<PartnerBusiness?> GetByExternalIdAsync(string externalId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<PartnerBusiness>(
            "[dbo].[PartnerBusiness_ReadByExternalId]",
            new { ExternalId = externalId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<PartnerBusiness?> GetByOrganizationIdAsync(Guid organizationId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<PartnerBusiness>(
            "[dbo].[PartnerBusiness_ReadByOrganizationId]",
            new { OrganizationId = organizationId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<PartnerBusiness>> GetManyAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<PartnerBusiness>(
            "[dbo].[PartnerBusiness_ReadMany]",
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }

    public async Task<ICollection<PartnerBusiness>> GetManyWaitingForDomainAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<PartnerBusiness>(
            "[dbo].[PartnerBusiness_ReadManyWaitingForDomain]",
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
