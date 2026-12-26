using Bit.Core.Auth.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Auth.Repositories;

public interface IAdminTwoStepRepository : IRepository<AdminTwoStep, Guid>
{
    Task<AdminTwoStep?> GetByEmailAsync(string email);
}
