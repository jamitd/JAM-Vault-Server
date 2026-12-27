using System.Data;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Billing.Repositories;

public class AccountPlanRepository(GlobalSettings globalSettings)
    : Repository<AccountPlan, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IAccountPlanRepository
{
    public async Task<AccountPlan?> GetByOrganizationIdAsync(Guid organizationId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<AccountPlan>(
            "[dbo].[AccountPlan_ReadByOrganizationId]",
            new { OrganizationId = organizationId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<AccountPlan?> GetByUserIdAsync(Guid userId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<AccountPlan>(
            "[dbo].[AccountPlan_ReadByUserId]",
            new { UserId = userId },
            commandType: CommandType.StoredProcedure);
    }

    public async Task<ICollection<AccountPlan>> GetManyPersonalEndedBeforeAsync(DateTime date)
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<AccountPlan>(
            "[dbo].[AccountPlan_ReadManyPersonalEndedBefore]",
            new { Date = date },
            commandType: CommandType.StoredProcedure);
        return results.ToList();
    }

    public async Task<ICollection<AccountPlanSource>> GetManySourcesByUserIdAsync(Guid userId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        var results = await connection.QueryAsync<AccountPlanSource>(
            "[dbo].[AccountPlan_ReadSourcesByUserId]",
            new { UserId = userId },
            commandType: CommandType.StoredProcedure);

        return results.ToList();
    }
}
