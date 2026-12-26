using System.Net.Mail;
using Bit.Core.Auth.Entities;
using Bit.Core.Auth.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Repositories;
using Bit.Core.Services;

namespace Bit.Core.Auth.MicrosoftSso;

/// <summary>
/// The rules that stop one business from signing in as people of another. An organization chooses its own Microsoft
/// tenant and controls every account in it, so what the tenant says about a person only counts for members of that
/// organization whose address is on a domain that the organization proved it owns.
/// </summary>
public class MicrosoftSignInCommand(
    IMicrosoftSsoOrganizationQuery microsoftSsoOrganizationQuery,
    IUserRepository userRepository,
    ISsoUserRepository ssoUserRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationDomainRepository organizationDomainRepository,
    IEventService eventService) : IMicrosoftSignInCommand
{
    public async Task<MicrosoftSignInResult> SignInAsync(MicrosoftIdentity identity, Guid organizationId)
    {
        // Read again, because the settings may have changed since the person was sent to Microsoft
        var organization = await microsoftSsoOrganizationQuery.GetByIdAsync(organizationId);
        if (organization is null)
        {
            return MicrosoftSignInError.NotAvailable;
        }

        if (identity.TenantId != organization.TenantId || !identity.IsMember)
        {
            return MicrosoftSignInError.WrongMicrosoftAccount;
        }

        var linkedUser = await userRepository.GetBySsoUserAsync(identity.ExternalId, organizationId);
        var user = linkedUser ?? await FindByEmailAsync(identity.VerifiedEmails);
        if (user is null)
        {
            return MicrosoftSignInError.NoAccount;
        }

        // These apply on every sign-in, not only the first. The person may have left or changed address since.
        if (!await IsOnVerifiedDomainAsync(user.Email, organizationId))
        {
            return MicrosoftSignInError.EmailNotOnVerifiedDomain;
        }

        var member = await organizationUserRepository.GetByOrganizationAsync(organizationId, user.Id);
        if (member?.Status is not (OrganizationUserStatusType.Accepted or OrganizationUserStatusType.Confirmed))
        {
            return MicrosoftSignInError.NotAMember;
        }

        if (linkedUser is null)
        {
            // A business can give a leaver's address to a new person. That person must not get the leaver's vault.
            if (await ssoUserRepository.GetByUserIdOrganizationIdAsync(organizationId, user.Id) is not null)
            {
                return MicrosoftSignInError.LinkedToAnotherMicrosoftAccount;
            }

            await ssoUserRepository.CreateAsync(new SsoUser
            {
                UserId = user.Id,
                OrganizationId = organizationId,
                ExternalId = identity.ExternalId,
            });
            await eventService.LogOrganizationUserEventAsync(member, EventType.OrganizationUser_FirstSsoLogin);
        }

        return user;
    }

    private async Task<User?> FindByEmailAsync(IEnumerable<string> emails)
    {
        foreach (var email in emails)
        {
            if (await userRepository.GetByEmailAsync(email) is { } user)
            {
                return user;
            }
        }
        return null;
    }

    private async Task<bool> IsOnVerifiedDomainAsync(string email, Guid organizationId)
    {
        if (!MailAddress.TryCreate(email, out var address))
        {
            return false;
        }

        var domains = await organizationDomainRepository.GetVerifiedDomainsByOrganizationIdsAsync([organizationId]);
        return domains.Any(domain => string.Equals(domain.DomainName, address.Host, StringComparison.OrdinalIgnoreCase));
    }
}
