namespace Bit.Core.Partner.Commands;

public interface ICheckPartnerDomainsCommand
{
    /// <summary>
    /// Looks for the DNS record of every domain that a business has not verified yet, and sends the invitations
    /// that were waiting for it.
    /// </summary>
    Task CheckAllAsync();
}
