using System.Data;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Partner;

public class PartnerSharedVaultRepository(GlobalSettings globalSettings)
    : Repository<PartnerSharedVault, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IPartnerSharedVaultRepository
{
    public async Task<ICollection<PartnerSharedVault>> GetManyByOrganizationIdAsync(Guid organizationId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<PartnerSharedVault>(
            "[dbo].[PartnerSharedVault_ReadManyByOrganizationId]",
            new { OrganizationId = organizationId },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
