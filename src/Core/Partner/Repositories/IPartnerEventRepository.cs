using Bit.Core.Partner.Entities;
using Bit.Core.Repositories;

namespace Bit.Core.Partner.Repositories;

public interface IPartnerEventRepository : IRepository<PartnerEvent, Guid>
{
    /// <summary>The events that should be sent by now, oldest first.</summary>
    Task<ICollection<PartnerEvent>> GetManyDueAsync(DateTime now, int limit);
}
