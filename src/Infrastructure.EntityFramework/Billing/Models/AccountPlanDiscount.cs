using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Billing.Models;

public class AccountPlanDiscount : Core.Billing.AccountPlans.Entities.AccountPlanDiscount
{
    public virtual AccountPlan AccountPlan { get; set; } = null!;
}

public class AccountPlanDiscountMapperProfile : Profile
{
    public AccountPlanDiscountMapperProfile()
    {
        CreateMap<Core.Billing.AccountPlans.Entities.AccountPlanDiscount, AccountPlanDiscount>()
            .ForMember(e => e.AccountPlan, options => options.Ignore())
            .ReverseMap();
    }
}
