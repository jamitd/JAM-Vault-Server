using AutoMapper;
using Bit.Infrastructure.EntityFramework.Models;

namespace Bit.Infrastructure.EntityFramework.Auth.Models;

public class AccountLock : Core.Auth.Entities.AccountLock
{
    public virtual User User { get; set; } = null!;
}

public class AccountLockMapperProfile : Profile
{
    public AccountLockMapperProfile()
    {
        CreateMap<Core.Auth.Entities.AccountLock, AccountLock>().ReverseMap();
    }
}
