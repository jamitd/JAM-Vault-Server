using Bit.Core.Billing.AccountPlans.Models;

namespace Bit.Core.Billing.AccountPlans.Repositories;

/// <summary>
/// Reads organizations, people and invitations as one list, newest first.
/// </summary>
public interface ICustomerRepository
{
    Task<ICollection<Customer>> SearchAsync(CustomerSearch search);
    Task<CustomerCounts> GetCountsAsync(DateTime now);
}
