using AutoMapper;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Infrastructure.EntityFramework.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoreAccountInvitation = Bit.Core.Billing.AccountPlans.Entities.AccountInvitation;
using EfAccountInvitation = Bit.Infrastructure.EntityFramework.Billing.Models.AccountInvitation;

namespace Bit.Infrastructure.EntityFramework.Billing.Repositories;

public class AccountInvitationRepository(IServiceScopeFactory serviceScopeFactory, IMapper mapper)
    : Repository<CoreAccountInvitation, EfAccountInvitation, Guid>(
        serviceScopeFactory, mapper, context => context.AccountInvitations), IAccountInvitationRepository
{
    public async Task<CoreAccountInvitation?> GetByEmailAsync(string email)
    {
        using var scope = ServiceScopeFactory.CreateScope();
        var dbContext = GetDatabaseContext(scope);

        var result = await dbContext.AccountInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Email == email);
        return Mapper.Map<CoreAccountInvitation>(result);
    }
}
