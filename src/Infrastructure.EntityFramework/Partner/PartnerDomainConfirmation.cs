using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerDomainConfirmation : Core.Partner.Entities.PartnerDomainConfirmation
{
}

public class PartnerDomainConfirmationMapperProfile : Profile
{
    public PartnerDomainConfirmationMapperProfile()
    {
        CreateMap<Core.Partner.Entities.PartnerDomainConfirmation, PartnerDomainConfirmation>().ReverseMap();
    }
}
