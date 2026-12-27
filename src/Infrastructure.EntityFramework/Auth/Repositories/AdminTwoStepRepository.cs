using AutoMapper;
using Bit.Core.Auth.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoreAdminTwoStep = Bit.Core.Auth.Entities.AdminTwoStep;
using EfAdminTwoStep = Bit.Infrastructure.EntityFramework.Auth.Models.AdminTwoStep;

namespace Bit.Infrastructure.EntityFramework.Auth.Repositories;

public class AdminTwoStepRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CoreAdminTwoStep, EfAdminTwoStep, Guid>(
        serviceScopeFactory, mapper, context => context.AdminTwoSteps), IAdminTwoStepRepository
{
    public async Task<CoreAdminTwoStep?> GetByEmailAsync(string email)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.AdminTwoSteps
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Email == email);
        return Mapper.Map<CoreAdminTwoStep>(result);
    }
}
