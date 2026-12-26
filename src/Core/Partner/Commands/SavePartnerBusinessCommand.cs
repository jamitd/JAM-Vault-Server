using System.Security.Cryptography;
using System.Text.Json;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Enums;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Queries;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;
using Bit.Core.Utilities;

namespace Bit.Core.Partner.Commands;

public class SavePartnerBusinessCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerContextQuery partnerContextQuery,
    IPartnerBusinessDetailsQuery detailsQuery,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IApplyPartnerBusinessCommand applyPartnerBusinessCommand,
    IInvitePartnerFirstOwnerCommand inviteFirstOwnerCommand,
    IPartnerMailService partnerMailService,
    PartnerBusinessLock partnerBusinessLock,
    TimeProvider timeProvider) : ISavePartnerBusinessCommand
{
    public async Task<CommandResult<SavePartnerBusinessResult>> SaveAsync(SavePartnerBusinessRequest request)
    {
        using var _ = await partnerBusinessLock.AcquireAsync(request.ExternalId);

        request = request with { EmailDomains = PartnerBusiness.NormalizeDomains(request.EmailDomains) };
        var hash = Hash(request);
        var business = await partnerBusinessRepository.GetByExternalIdAsync(request.ExternalId);
        if (business is not null && request.Revision <= business.Revision)
        {
            return request.Revision == business.Revision && business.RequestHash == hash
                ? new SavePartnerBusinessResult(await detailsQuery.GetAsync(business), false)
                : new PartnerStaleRevision();
        }

        // Everything that can be refused is checked before anything is changed.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var context = business is null ? null : await partnerContextQuery.GetAsync(business);
        var error = await ValidateAsync(request, context, now);
        if (error is not null)
        {
            return error;
        }

        business ??= await CreateBusinessAsync(request, now);
        var created = business.Revision == 0;
        var previousStatus = business.Status;
        UpdateRecord(business, request, context, now);

        if (business.Status == PartnerBusinessStatus.Closed && context is { HasOwners: false })
        {
            await CancelSetupAsync(business, context);
        }

        await applyPartnerBusinessCommand.ApplyAsync(business);

        if (context is { HasOwners: true } && business.Status != previousStatus)
        {
            // This comes before the revision is recorded, so that a repeat sends the email if it failed.
            await partnerMailService.SendStatusChangedAsync(context.GetOwnerEmails(), business);
        }

        business.RequestHash = hash;
        business.Revision = request.Revision;
        business.RevisionDate = now;
        await partnerBusinessRepository.ReplaceAsync(business);
        await inviteFirstOwnerCommand.InviteIfReadyAsync(business);

        return new SavePartnerBusinessResult(await detailsQuery.GetAsync(business), created);
    }

    private async Task<Error?> ValidateAsync(
        SavePartnerBusinessRequest request, PartnerContext? context, DateTime now)
    {
        var domains = request.EmailDomains;
        if (request.StudentSeats > (long)request.Seats * PartnerBusiness.StudentsPerSeat)
        {
            return new PartnerInvalidRequest(
                $"studentSeats can be at most {PartnerBusiness.StudentsPerSeat} times seats.");
        }

        if (request.Seats > 0 && domains.Count == 0)
        {
            return new PartnerInvalidRequest("emailDomains needs at least one domain when seats is above 0.");
        }

        if (request.FirstOwner is not null && context is not { HasOwners: true } &&
            !domains.Any(d => PartnerBusiness.IsOnDomain(request.FirstOwner.WorkEmail, d)))
        {
            return new PartnerInvalidRequest("The first owner's workEmail must be on one of emailDomains.");
        }

        if (request.Seats > 0 && request.Status != PartnerBusinessStatus.Closed && request.FirstOwner is null &&
            !KnowsFirstOwner(context))
        {
            return new PartnerInvalidRequest("firstOwner is required the first time a business has seats.");
        }

        if (context is not null)
        {
            var staff = context.CountStaff(now);
            if (request.Seats < staff)
            {
                return new PartnerSeatsExceeded(staff);
            }

            var students = context.CountStudents(now);
            if (request.StudentSeats < students)
            {
                return new PartnerStudentSeatsExceeded(students);
            }

            if (RemovesDomainInUse(context, domains, now))
            {
                return new PartnerDomainHasAccounts();
            }
        }

        foreach (var domain in domains)
        {
            var claimedBy = await organizationDomainRepository.GetClaimedDomainsByDomainNameAsync(domain);
            if (claimedBy.Any(d => d.OrganizationId != context?.Business.OrganizationId))
            {
                return new PartnerDomainInUse();
            }
        }

        return null;
    }

    private static bool KnowsFirstOwner(PartnerContext? context) => context is not null &&
        (context.HasOwners || context.Business.FirstOwnerEmail is not null || HasInvitedOwner(context));

    private static bool HasInvitedOwner(PartnerContext context) =>
        context.OrganizationUsers.Values.Any(u => u.Type == OrganizationUserType.Owner);

    private static bool RemovesDomainInUse(PartnerContext context, IReadOnlyList<string> domains, DateTime now)
    {
        var removed = context.Domains.Select(d => d.DomainName)
            .Concat(context.Business.GetEmailDomains())
            .Where(name => !domains.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        // Members who have been revoked count, because their locked accounts still have to be deleted.
        var emails = context.OrganizationUsers.Values.Select(u => u.Email)
            .Concat(context.Members.Where(m => m.IsWaitingForInvitation(now)).Select(m => m.Email))
            .Concat(context.Members.SelectMany(m => new[] { m.NewEmail, m.PendingEmail }))
            .OfType<string>();
        return emails.Any(email => removed.Any(domain => PartnerBusiness.IsOnDomain(email, domain)));
    }

    private async Task<PartnerBusiness> CreateBusinessAsync(SavePartnerBusinessRequest request, DateTime now) =>
        await partnerBusinessRepository.CreateAsync(new PartnerBusiness
        {
            ExternalId = request.ExternalId,
            OrganizationId = CoreHelpers.GenerateComb(),
            Name = request.Name,
            CreationDate = now,
            RevisionDate = now,
        });

    /// <summary>
    /// Closing and new domains wait for an owner, if there is one. Everything else takes effect at once.
    /// </summary>
    private static void UpdateRecord(
        PartnerBusiness business, SavePartnerBusinessRequest request, PartnerContext? context, DateTime now)
    {
        var hasOwners = context is { HasOwners: true };
        var closes = request.Status == PartnerBusinessStatus.Closed && business.Status != PartnerBusinessStatus.Closed;
        var newDomains = hasOwners ? request.EmailDomains.Except(business.GetEmailDomains()).ToList() : [];
        var waitsToClose = closes && hasOwners;

        // A request that is already waiting keeps its date, so that sending it again cannot keep it open for ever.
        if (business.PendingClose != waitsToClose || !business.GetPendingDomains().SequenceEqual(newDomains))
        {
            business.SetPending(waitsToClose, newDomains, now);
        }

        if (!waitsToClose)
        {
            business.SetStatus(request.Status, now);
        }

        business.Name = request.Name;
        business.Seats = request.Seats;
        business.StudentSeats = request.StudentSeats;
        business.FamilyOffer = request.FamilyOffer;
        business.SetEmailDomains(request.EmailDomains.Except(newDomains));

        // Once the owner has been invited, the portal's copy is ignored.
        if (hasOwners || (context is not null && HasInvitedOwner(context)))
        {
            return;
        }

        if (request.Seats == 0)
        {
            business.FirstOwnerStaffId = null;
            business.FirstOwnerEmail = null;
        }
        else if (request.FirstOwner is not null)
        {
            business.FirstOwnerStaffId = request.FirstOwner.StaffId;
            business.FirstOwnerEmail = request.FirstOwner.WorkEmail;
        }
    }

    /// <summary>
    /// A business that closes before its first owner has finished setup must not be set up by an old invitation.
    /// </summary>
    private async Task CancelSetupAsync(PartnerBusiness business, PartnerContext context)
    {
        foreach (var organizationUser in context.OrganizationUsers.Values.Where(u => u.UserId is null))
        {
            await organizationUserRepository.DeleteAsync(new() { Id = organizationUser.Id });
        }

        business.FirstOwnerStaffId = null;
        business.FirstOwnerEmail = null;
    }

    private static string Hash(SavePartnerBusinessRequest request) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
}
