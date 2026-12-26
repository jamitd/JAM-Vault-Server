using Bit.Core.Partner.Entities;

namespace Bit.Core.Partner.Commands;

public interface IInvitePartnerFirstOwnerCommand
{
    /// <summary>
    /// Invites the business's first owner to set up its vault, if they have not been invited yet and the domain of
    /// their email address has been verified. Does nothing otherwise.
    /// </summary>
    Task InviteIfReadyAsync(PartnerBusiness business);
}
