using AutoMapper;
using Bit.Infrastructure.EntityFramework.AdminConsole.Models;
using Bit.Infrastructure.EntityFramework.Models;

namespace Bit.Infrastructure.EntityFramework.Billing.Models;

public class AccountPlan : Core.Billing.AccountPlans.Entities.AccountPlan
{
    public virtual Organization? Organization { get; set; }
    public virtual User? User { get; set; }
}

public class AccountPlanMapperProfile : Profile
{
    public AccountPlanMapperProfile()
    {
        CreateMap<Core.Billing.AccountPlans.Entities.AccountPlan, AccountPlan>().ReverseMap();
    }
}
