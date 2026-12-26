using System.Data;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Partner;

public class PartnerManualApprovalRepository(GlobalSettings globalSettings)
    : BaseRepository(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IPartnerManualApprovalRepository
{
    public async Task CreateAsync(PartnerManualApproval approval)
    {
        approval.SetNewId();
        await using var connection = new SqlConnection(ConnectionString);

        await connection.ExecuteAsync(
            "[dbo].[PartnerManualApproval_Create]",
            approval,
            commandType: CommandType.StoredProcedure);
    }

    public async Task UpdateOutcomeAsync(PartnerManualApproval approval)
    {
        await using var connection = new SqlConnection(ConnectionString);

        await connection.ExecuteAsync(
            "[dbo].[PartnerManualApproval_UpdateOutcome]",
            new { approval.Id, approval.ProcessedDate, approval.Problem },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<PartnerManualApproval>> GetManyByPartnerBusinessIdAsync(Guid partnerBusinessId)
    {
        await using var connection = new SqlConnection(ReadOnlyConnectionString);

        var results = await connection.QueryAsync<PartnerManualApproval>(
            "[dbo].[PartnerManualApproval_ReadManyByPartnerBusinessId]",
            new { PartnerBusinessId = partnerBusinessId },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }
}
