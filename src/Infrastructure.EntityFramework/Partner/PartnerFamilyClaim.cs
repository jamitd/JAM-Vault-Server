using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerFamilyClaim : Core.Partner.Entities.PartnerFamilyClaim
{
}

public class PartnerFamilyClaimMapperProfile : Profile
{
    public PartnerFamilyClaimMapperProfile()
    {
        CreateMap<Core.Partner.Entities.PartnerFamilyClaim, PartnerFamilyClaim>().ReverseMap();
    }
}
