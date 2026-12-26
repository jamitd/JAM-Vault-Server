using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Models;

namespace Bit.Core.Partner.Queries;

public interface IPartnerBusinessDetailsQuery
{
    /// <summary>
    /// Describes the business as it is now, or returns null when the portal has never sent it.
    /// </summary>
    Task<PartnerBusinessDetails?> GetAsync(string externalId);

    /// <inheritdoc cref="GetAsync(string)"/>
    Task<PartnerBusinessDetails> GetAsync(PartnerBusiness business);
}
