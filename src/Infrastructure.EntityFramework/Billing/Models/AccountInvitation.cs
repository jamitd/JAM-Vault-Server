using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Billing.Models;

public class AccountInvitation : Core.Billing.AccountPlans.Entities.AccountInvitation
{
}

public class AccountInvitationMapperProfile : Profile
{
    public AccountInvitationMapperProfile()
    {
        CreateMap<Core.Billing.AccountPlans.Entities.AccountInvitation, AccountInvitation>().ReverseMap();
    }
}
