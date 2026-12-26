using Bit.Core.Partner.Queries;

namespace Bit.Admin.Models;

public record PartnerRequestsModel(IReadOnlyList<PartnerBusinessWaitingRequests> Businesses);
