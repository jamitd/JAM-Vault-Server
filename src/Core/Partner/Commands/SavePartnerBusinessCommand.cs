using System.Net;
using Bit.Core.AdminConsole.AbilitiesCache;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationDomains.Interfaces;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.Enums;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Repositories;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Commands;

public class SavePartnerBusinessCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerBusinessDetailsQuery detailsQuery,
    IOrganizationRepository organizationRepository,
    IOrganizationApiKeyRepository organizationApiKeyRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IOrganizationAbilityCacheService organizationAbilityCacheService,
    ICreateOrganizationDomainCommand createOrganizationDomainCommand,
    IDeleteOrganizationDomainCommand deleteOrganizationDomainCommand,
    IInvitePartnerFirstOwnerCommand inviteFirstOwnerCommand,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    TimeProvider timeProvider) : ISavePartnerBusinessCommand
{
    public async Task<CommandResult<SavePartnerBusinessResult>> SaveAsync(SavePartnerBusinessRequest request)
    {
        var business = await partnerBusinessRepository.GetByExternalIdAsync(request.ExternalId);
        var domains = PartnerBusiness.NormalizeDomains(request.EmailDomains);

        if (business is not null && request.Revision <= business.Revision)
        {
            return request.Revision == business.Revision && Matches(business, request, domains)
                ? new SavePartnerBusinessResult(await detailsQuery.GetAsync(business), false)
                : new PartnerStaleRevision();
        }

        var organization = business is null
            ? null
            : await organizationRepository.GetByIdAsync(business.OrganizationId);

        // Everything that can be refused is checked before anything is changed.
        var error = await ValidateAsync(request, organization, domains);
        if (error is not null)
        {
            return error;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        business ??= await CreateBusinessAsync(request, now);

        if (organization is not null)
        {
            await UpdateOrganizationAsync(organization, request, now);
        }
        else if (request.Seats > 0)
        {
            organization = await CreateOrganizationAsync(business.OrganizationId, request, now);
        }

        if (organization is not null)
        {
            var planResult = await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
                AccountPlanType.Business, organization.Id, null, request.Status == PartnerBusinessStatus.Suspended));
            if (planResult.IsError)
            {
                return planResult.AsError;
            }

            await SaveDomainsAsync(organization.Id, domains);
        }

        // Once the owner has been invited, the organization has an owner and the portal's copy is ignored.
        if (request.FirstOwner is not null && organization?.Status == OrganizationStatusType.Pending &&
            !await HasOwnerAsync(organization.Id))
        {
            business.FirstOwnerStaffId = request.FirstOwner.StaffId;
            business.FirstOwnerEmail = request.FirstOwner.WorkEmail;
        }

        var created = business.Revision == 0;
        ApplyRequest(business, request, domains, now);
        business.Revision = request.Revision;
        await partnerBusinessRepository.ReplaceAsync(business);
        await inviteFirstOwnerCommand.InviteIfReadyAsync(business);

        return new SavePartnerBusinessResult(await detailsQuery.GetAsync(business), created);
    }

    private static bool Matches(
        PartnerBusiness business, SavePartnerBusinessRequest request, IReadOnlyList<string> domains) =>
        business.Name == request.Name &&
        business.Status == request.Status &&
        business.Seats == request.Seats &&
        business.StudentSeats == request.StudentSeats &&
        business.FamilyOffer == request.FamilyOffer &&
        business.GetEmailDomains().SequenceEqual(domains);

    private async Task<Error?> ValidateAsync(
        SavePartnerBusinessRequest request, Organization? organization, IReadOnlyList<string> domains)
    {
        // Closing leads to deletion, so it stays off until an owner can be asked to approve it.
        if (request.Status == PartnerBusinessStatus.Closed)
        {
            return new PartnerInvalidRequest("Closing a business is not available yet.");
        }

        if (request.StudentSeats > (long)request.Seats * PartnerBusiness.StudentsPerSeat)
        {
            return new PartnerInvalidRequest(
                $"studentSeats can be at most {PartnerBusiness.StudentsPerSeat} times seats.");
        }

        if (request.Seats > 0 && domains.Count == 0)
        {
            return new PartnerInvalidRequest("emailDomains needs at least one domain when seats is above 0.");
        }

        if (request.FirstOwner is not null &&
            organization is null or { Status: OrganizationStatusType.Pending } &&
            !domains.Any(d => PartnerBusiness.IsOnDomain(request.FirstOwner.WorkEmail, d)))
        {
            return new PartnerInvalidRequest("The first owner's workEmail must be on one of emailDomains.");
        }

        if (organization is null && request.Seats > 0 && request.FirstOwner is null)
        {
            return new PartnerInvalidRequest("firstOwner is required the first time a business has seats.");
        }

        if (organization is not null)
        {
            var seatsUsed = await organizationRepository.GetOccupiedSeatCountByOrganizationIdAsync(organization.Id);
            if (request.Seats < seatsUsed.Total)
            {
                return new PartnerSeatsExceeded(seatsUsed.Total);
            }

            if (await RemovesDomainInUseAsync(organization.Id, domains))
            {
                return new PartnerDomainHasAccounts();
            }
        }

        foreach (var domain in domains)
        {
            var claimedBy = await organizationDomainRepository.GetClaimedDomainsByDomainNameAsync(domain);
            if (claimedBy.Any(d => d.OrganizationId != organization?.Id))
            {
                return new PartnerDomainInUse();
            }
        }

        return null;
    }

    private async Task<bool> RemovesDomainInUseAsync(Guid organizationId, IReadOnlyList<string> domains)
    {
        var current = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(organizationId);
        var removed = current
            .Select(d => d.DomainName)
            .Where(name => !domains.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (removed.Count == 0)
        {
            return false;
        }

        // Members who have been revoked count, because their locked accounts still have to be deleted.
        var members = await organizationUserRepository.GetManyDetailsByOrganizationAsync(organizationId);
        return members.Any(m => m.Email is not null && removed.Any(d => PartnerBusiness.IsOnDomain(m.Email, d)));
    }

    private async Task<bool> HasOwnerAsync(Guid organizationId) =>
        (await organizationUserRepository.GetManyByOrganizationAsync(
            organizationId, OrganizationUserType.Owner)).Count > 0;

    private async Task<PartnerBusiness> CreateBusinessAsync(SavePartnerBusinessRequest request, DateTime now)
    {
        var business = new PartnerBusiness
        {
            ExternalId = request.ExternalId,
            OrganizationId = CoreHelpers.GenerateComb(),
            Name = request.Name,
            CreationDate = now,
            RevisionDate = now,
        };
        return await partnerBusinessRepository.CreateAsync(business);
    }

    private static void ApplyRequest(
        PartnerBusiness business, SavePartnerBusinessRequest request, IReadOnlyList<string> domains, DateTime now)
    {
        business.Name = request.Name;
        business.Status = request.Status;
        business.Seats = request.Seats;
        business.StudentSeats = request.StudentSeats;
        business.FamilyOffer = request.FamilyOffer;
        business.SetEmailDomains(domains);
        business.RevisionDate = now;
    }

    private async Task UpdateOrganizationAsync(
        Organization organization, SavePartnerBusinessRequest request, DateTime now)
    {
        var name = WebUtility.HtmlEncode(request.Name);
        var seats = request.Seats + request.StudentSeats;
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
    private async Task<Organization> CreateOrganizationAsync(
        Guid organizationId, SavePartnerBusinessRequest request, DateTime now)
    {
        var organization = new Organization
        {
            Id = organizationId,
            Name = WebUtility.HtmlEncode(request.Name),
            BillingEmail = request.FirstOwner!.WorkEmail,
            Plan = "Enterprise (Annually)",
            PlanType = PlanType.EnterpriseAnnually,
            Seats = request.Seats + request.StudentSeats,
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
        return organization;
    }

    private async Task SaveDomainsAsync(Guid organizationId, IReadOnlyList<string> domains)
    {
        var existing = await organizationDomainRepository.GetDomainsByOrganizationIdAsync(organizationId);

        foreach (var domain in existing.Where(d => !domains.Contains(d.DomainName, StringComparer.OrdinalIgnoreCase)))
        {
            await deleteOrganizationDomainCommand.DeleteAsync(domain);
        }

        var existingNames = existing.Select(d => d.DomainName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var domain in domains.Where(d => !existingNames.Contains(d)))
        {
            await createOrganizationDomainCommand.CreateAsync(
                new OrganizationDomain { OrganizationId = organizationId, DomainName = domain });
        }
    }
}
