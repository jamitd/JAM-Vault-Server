using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;

namespace Bit.Core.Partner.Commands;

public record PartnerFirstOwner(string StaffId, string WorkEmail);

public record SavePartnerBusinessRequest(
    string ExternalId,
    long Revision,
    string Name,
    PartnerBusinessStatus Status,
    int Seats,
    int StudentSeats,
    PartnerFamilyOffer FamilyOffer,
    IReadOnlyList<string> EmailDomains,
    PartnerFirstOwner? FirstOwner);

public record SavePartnerBusinessResult(PartnerBusinessDetails Details, bool Created);

public interface ISavePartnerBusinessCommand
{
    /// <summary>
    /// Makes the business match the request. The revision is recorded last, so a request that was interrupted
    /// can be sent again and carries on from where it stopped.
    /// </summary>
    Task<CommandResult<SavePartnerBusinessResult>> SaveAsync(SavePartnerBusinessRequest request);
}
