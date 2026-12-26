using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationDomains.Interfaces;
using Bit.Core.Entities;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Microsoft.Extensions.Logging;

namespace Bit.Core.Partner.Commands;

public class CheckPartnerDomainsCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IDnsResolverService dnsResolverService,
    IVerifyOrganizationDomainCommand verifyOrganizationDomainCommand,
    IInvitePartnerFirstOwnerCommand inviteFirstOwnerCommand,
    PartnerBusinessLock partnerBusinessLock,
    ILogger<CheckPartnerDomainsCommand> logger) : ICheckPartnerDomainsCommand
{
    public async Task CheckAllAsync()
    {
        foreach (var business in await partnerBusinessRepository.GetManyWaitingForDomainAsync())
        {
            try
            {
                await CheckAsync(business);
            }
            catch (Exception exception)
            {
                // One business must not hold up the others.
                logger.LogError(exception, "Checking the domains of partner business {BusinessId} failed.", business.Id);
            }
        }
    }

    private async Task CheckAsync(PartnerBusiness business)
    {
        var domains = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(business.OrganizationId);
        foreach (var domain in domains.Where(d => d.VerifiedDate is null))
        {
            // The record is looked up first because a failed verification is written to the business's event log,
            // and this runs every hour.
            if (await HasRecordAsync(domain))
            {
                await verifyOrganizationDomainCommand.SystemVerifyOrganizationDomainAsync(domain);
            }
            else
            {
                // A domain that has not been checked for a week is deleted, and its DNS value with it.
                domain.SetLastCheckedDate();
                await organizationDomainRepository.ReplaceAsync(domain);
            }
        }

        // The record may have changed while the DNS records were looked up.
        using var _ = await partnerBusinessLock.AcquireAsync(business.ExternalId);
        await inviteFirstOwnerCommand.InviteIfReadyAsync(
            (await partnerBusinessRepository.GetByExternalIdAsync(business.ExternalId))!);
    }

    private async Task<bool> HasRecordAsync(OrganizationDomain domain)
    {
        try
        {
            return await dnsResolverService.ResolveAsync(domain.DomainName, domain.Txt);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Looking up the DNS record for domain {DomainId} failed.", domain.Id);
            return false;
        }
    }
}
