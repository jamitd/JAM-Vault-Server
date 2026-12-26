using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerSharedVault : Core.Partner.Entities.PartnerSharedVault
{
}

public class PartnerSharedVaultMapperProfile : Profile
{
    public PartnerSharedVaultMapperProfile()
    {
        CreateMap<Core.Partner.Entities.PartnerSharedVault, PartnerSharedVault>().ReverseMap();
    }
}
