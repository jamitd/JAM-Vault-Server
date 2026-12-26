using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationDomains.Interfaces;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using OneOf.Types;

namespace Bit.Core.Partner.Commands;

/// <summary>
/// Trusts a business's domain because a member of JAM staff knows that it belongs to the business.
/// </summary>
/// <remarks>
/// Only the admin site may use this, and never the portal's API, so that breaking into the portal is not enough to
/// get a domain trusted. The admin site is a separate process, so this leaves the business's own record alone. The
/// API's background job then sends the invitations that were waiting.
/// </remarks>
public interface IConfirmPartnerDomainCommand
{
    /// <param name="domainId">The ID and not the name, so that what is confirmed is exactly what was shown.</param>
    /// <param name="confirmedBy">The email address of the member of JAM staff.</param>
    Task<CommandResult> ConfirmAsync(string businessExternalId, Guid domainId, string confirmedBy);
}

public class ConfirmPartnerDomainCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerDomainConfirmationRepository confirmationRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IVerifyOrganizationDomainCommand verifyOrganizationDomainCommand,
    TimeProvider timeProvider) : IConfirmPartnerDomainCommand
{
    public async Task<CommandResult> ConfirmAsync(string businessExternalId, Guid domainId, string confirmedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmedBy);

        var business = await partnerBusinessRepository.GetByExternalIdAsync(businessExternalId);
        var domain = business is null
            ? null
            : (await organizationDomainRepository.GetDomainsByOrganizationIdAsync(business.OrganizationId))
                .FirstOrDefault(d => d.Id == domainId);
        if (business is null || domain is null)
        {
            return new PartnerDomainNotWaiting();
        }

        if (domain.VerifiedDate.HasValue)
        {
            return new None();
        }

        if (business.Status == PartnerBusinessStatus.Closed)
        {
            return new PartnerDomainNotWaiting();
        }

        if (PublicEmailDomains.Contains(domain.DomainName))
        {
            return new PartnerPublicEmailDomain();
        }

        var claimedBy = await organizationDomainRepository.GetClaimedDomainsByDomainNameAsync(domain.DomainName);
        if (claimedBy.Count > 0)
        {
            return new PartnerDomainInUse();
        }

        // Recorded first, so that no domain is ever trusted without a record of who vouched for it.
        await confirmationRepository.CreateAsync(new PartnerDomainConfirmation
        {
            PartnerBusinessId = business.Id,
            DomainName = domain.DomainName,
            ConfirmedBy = confirmedBy,
            CreationDate = timeProvider.GetUtcNow().UtcDateTime,
        });
        await verifyOrganizationDomainCommand.SystemTrustOrganizationDomainAsync(domain);
        return new None();
    }
}
