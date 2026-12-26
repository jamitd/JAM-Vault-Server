using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerMember : Core.Partner.Entities.PartnerMember
{
}

public class PartnerMemberMapperProfile : Profile
{
    public PartnerMemberMapperProfile()
    {
        CreateMap<Core.Partner.Entities.PartnerMember, PartnerMember>().ReverseMap();
    }
}
