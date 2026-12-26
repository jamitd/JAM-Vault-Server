using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerEvent : Core.Partner.Entities.PartnerEvent
{
}

public class PartnerEventMapperProfile : Profile
{
    public PartnerEventMapperProfile()
    {
        CreateMap<Core.Partner.Entities.PartnerEvent, PartnerEvent>().ReverseMap();
    }
}
