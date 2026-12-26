using AutoMapper;

namespace Bit.Infrastructure.EntityFramework.Partner;

public class PartnerManualApproval : Core.Partner.Entities.PartnerManualApproval
{
}

public class PartnerManualApprovalMapperProfile : Profile
{
    public PartnerManualApprovalMapperProfile()
    {
        CreateMap<Core.Partner.Entities.PartnerManualApproval, PartnerManualApproval>().ReverseMap();
    }
}
