using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.AccountDeletion;

public class ScheduledDeletion : Core.AccountDeletion.Entities.ScheduledDeletion
{
}

public class ScheduledDeletionMapperProfile : Profile
{
    public ScheduledDeletionMapperProfile()
    {
        CreateMap<Core.AccountDeletion.Entities.ScheduledDeletion, ScheduledDeletion>().ReverseMap();
    }
}
