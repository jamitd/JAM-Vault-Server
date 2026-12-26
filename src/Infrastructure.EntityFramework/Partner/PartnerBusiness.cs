using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerBusiness : Core.Partner.Entities.PartnerBusiness
{
}

public class PartnerBusinessMapperProfile : Profile
{
    public PartnerBusinessMapperProfile()
    {
        CreateMap<Core.Partner.Entities.PartnerBusiness, PartnerBusiness>().ReverseMap();
    }
}
