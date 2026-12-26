using System.Net;
using Bit.Core.AdminConsole.AbilitiesCache;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationDomains.Interfaces;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.Enums;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Repositories;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Commands;

public interface IApplyPartnerBusinessCommand
{
    /// <summary>
    /// Makes the business's organization, plan and domains match its record. It can be repeated safely. It does nothing
    /// until the business has seats, which is when the organization is created.
    /// </summary>
    Task ApplyAsync(PartnerBusiness business);
}

public class ApplyPartnerBusinessCommand(
    IOrganizationRepository organizationRepository,
    IOrganizationApiKeyRepository organizationApiKeyRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IOrganizationAbilityCacheService organizationAbilityCacheService,
    ICreateOrganizationDomainCommand createOrganizationDomainCommand,
    IDeleteOrganizationDomainCommand deleteOrganizationDomainCommand,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    TimeProvider timeProvider) : IApplyPartnerBusinessCommand
{
    public async Task ApplyAsync(PartnerBusiness business)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var organization = await organizationRepository.GetByIdAsync(business.OrganizationId);
        if (organization is not null)
        {
            await UpdateOrganizationAsync(organization, business, now);
        }
        else if (business is { Seats: > 0, Status: not PartnerBusinessStatus.Closed })
        {
            await CreateOrganizationAsync(business, now);
        }
        else
        {
            return;
        }

        var viewOnly = business.Status is PartnerBusinessStatus.Suspended or PartnerBusinessStatus.Closed;
        var planResult = await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            AccountPlanType.Business, business.OrganizationId, null, viewOnly));
        if (planResult.IsError)
        {
            throw new InvalidOperationException(
                $"Saving the plan of a partner business failed: {planResult.AsError.GetType().Name}.");
        }

        await SaveDomainsAsync(business);
    }

    private async Task UpdateOrganizationAsync(Organization organization, PartnerBusiness business, DateTime now)
    {
        var name = WebUtility.HtmlEncode(business.Name);
        var seats = business.Seats + business.StudentSeats;
        if (organization.Name == name && organization.Seats == seats)
        {
            return;
        }

        organization.Name = name;
        organization.Seats = seats;
        organization.RevisionDate = now;
        await organizationRepository.ReplaceAsync(organization);
        await organizationAbilityCacheService.UpsertOrganizationAbilityAsync(organization);
    }

    /// <summary>
    /// The organization stays disabled and pending until the first owner's device has created its keys.
    /// </summary>
    private async Task CreateOrganizationAsync(PartnerBusiness business, DateTime now)
    {
        var organization = new Organization
        {
            Id = business.OrganizationId,
            Name = WebUtility.HtmlEncode(business.Name),
            BillingEmail = business.FirstOwnerEmail!,
            Plan = "Enterprise (Annually)",
            PlanType = PlanType.EnterpriseAnnually,
            Seats = business.Seats + business.StudentSeats,
            Status = OrganizationStatusType.Pending,
            Enabled = false,
            UsePasswordManager = true,
            UsersGetPremium = true,
            UsePolicies = true,
            UseGroups = true,
            UseDirectory = true,
            UseEvents = true,
            UseTotp = true,
            Use2fa = true,
            UseApi = true,
            UseSso = true,
            UseResetPassword = true,
            UseCustomPermissions = true,
            UseMyItems = true,
            UseOrganizationDomains = true,
            CreationDate = now,
            RevisionDate = now,
        };

        await organizationRepository.CreateAsync(organization);
        await organizationApiKeyRepository.CreateAsync(new OrganizationApiKey
        {
            OrganizationId = organization.Id,
            ApiKey = CoreHelpers.SecureRandomString(30),
            Type = OrganizationApiKeyType.Default,
            RevisionDate = now,
        });
        await organizationAbilityCacheService.UpsertOrganizationAbilityAsync(organization);
    }

    private async Task SaveDomainsAsync(PartnerBusiness business)
    {
        var domains = business.GetEmailDomains();
        var existing = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(business.OrganizationId);

        foreach (var domain in existing.Where(d => !domains.Contains(d.DomainName, StringComparer.OrdinalIgnoreCase)))
        {
            await deleteOrganizationDomainCommand.DeleteAsync(domain);
        }

        var existingNames = existing.Select(d => d.DomainName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var domain in domains.Where(d => !existingNames.Contains(d)))
        {
            await createOrganizationDomainCommand.CreateAsync(
                new OrganizationDomain { OrganizationId = business.OrganizationId, DomainName = domain });
        }
    }
}
