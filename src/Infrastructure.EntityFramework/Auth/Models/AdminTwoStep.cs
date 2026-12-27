using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Auth.Models;

public class AdminTwoStep : Core.Auth.Entities.AdminTwoStep
{
}

public class AdminTwoStepMapperProfile : Profile
{
    public AdminTwoStepMapperProfile()
    {
        CreateMap<Core.Auth.Entities.AdminTwoStep, AdminTwoStep>().ReverseMap();
    }
}
