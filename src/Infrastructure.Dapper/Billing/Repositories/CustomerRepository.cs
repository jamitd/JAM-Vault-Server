using System.Data;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Settings;
using Bit.Infrastructure.Dapper.Repositories;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Bit.Infrastructure.Dapper.Billing.Repositories;

public class CustomerRepository(GlobalSettings globalSettings)
    : BaseRepository(
        globalSettings.SqlServer.ConnectionString,
        globalSettings.SqlServer.ReadOnlyConnectionString), ICustomerRepository
{
    public async Task<ICollection<Customer>> SearchAsync(CustomerSearch search)
    {
        await using var connection = new SqlConnection(ReadOnlyConnectionString);

        var results = await connection.QueryAsync<Customer>(
            "[dbo].[Customer_Search]",
            search,
            commandType: CommandType.StoredProcedure);

        return results.ToList();
    }

    public async Task<CustomerCounts> GetCountsAsync(DateTime now)
    {
        await using var connection = new SqlConnection(ReadOnlyConnectionString);

        return await connection.QuerySingleAsync<CustomerCounts>(
            "[dbo].[Customer_ReadCounts]",
            new { Now = now, GraceStart = CustomerSearchDates.GetGraceStart(now) },
            commandType: CommandType.StoredProcedure);
    }
}
