using System.Data;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Billing.Repositories;

public class AccountPlanDiscountRepository(GlobalSettings globalSettings)
    : Repository<AccountPlanDiscount, Guid>(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), IAccountPlanDiscountRepository
{
    public async Task<AccountPlanDiscount?> GetByAccountPlanIdAsync(Guid accountPlanId)
    {
        await using var connection = new SqlConnection(ConnectionString);

        return await connection.QuerySingleOrDefaultAsync<AccountPlanDiscount>(
            "[dbo].[AccountPlanDiscount_ReadByAccountPlanId]",
            new { AccountPlanId = accountPlanId },
            commandType: CommandType.StoredProcedure);
    }
}
