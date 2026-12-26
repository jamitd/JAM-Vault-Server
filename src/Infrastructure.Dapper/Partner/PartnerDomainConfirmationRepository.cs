using System.Data;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Partner;

public class PartnerDomainConfirmationRepository(GlobalSettings globalSettings)
    : BaseRepository(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IPartnerDomainConfirmationRepository
{
    public async Task CreateAsync(PartnerDomainConfirmation confirmation)
    {
        confirmation.SetNewId();
        await using var connection = new SqlConnection(ConnectionString);

        await connection.ExecuteAsync(
            "[dbo].[PartnerDomainConfirmation_Create]",
            confirmation,
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<PartnerDomainConfirmation>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId)
    {
        await using var connection = new SqlConnection(ReadOnlyConnectionString);

        var results = await connection.QueryAsync<PartnerDomainConfirmation>(
            "[dbo].[PartnerDomainConfirmation_ReadManyByPartnerBusinessId]",
            new { PartnerBusinessId = partnerBusinessId },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
