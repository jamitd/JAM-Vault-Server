using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Platform.Models;

public class AdminActivity : Core.Platform.AdminActivity.AdminActivity
{
}

public class AdminActivityMapperProfile : Profile
{
    public AdminActivityMapperProfile()
    {
        CreateMap<Core.Platform.AdminActivity.AdminActivity, AdminActivity>().ReverseMap();
    }
}
