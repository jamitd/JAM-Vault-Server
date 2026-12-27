using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Billing.AccountPlans.Repositories;

public interface IAccountInvitationRepository : IRepository<AccountInvitation, Guid>
{
    Task<AccountInvitation?> GetByEmailAsync(string email);
}
