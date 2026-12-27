using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Entities;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Models;
using Bit.Core.Partner.Repositories;
using Bit.Core.Partner.Services;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Tokens;

namespace Bit.Core.Partner.Commands;

public record PartnerEmailChange(string BusinessName, string CurrentEmail, string NewEmail);

/// <summary>
/// Changes the address that someone signs in to a work account with. Whoever controls that address could try to take
/// over the account, so the person has to agree from the current address before a code goes to the new one.
/// </summary>
public interface IChangePartnerWorkEmailCommand
{
    /// <summary>Whether the user has to agree from their current address before they can use the new one.</summary>
    Task<bool> NeedsAgreementAsync(User user, string newEmail);

    /// <summary>Asks for the user's agreement by an email to their current address.</summary>
    Task AskAsync(User user, string newEmail);

    /// <summary>What the link in that email is about.</summary>
    Task<CommandResult<PartnerEmailChange>> GetAsync(string token);

    /// <summary>Records that the person agrees, and sends a code to the new address.</summary>
    Task<CommandResult<PartnerEmailChange>> AgreeAsync(string token);

    /// <summary>Drops the change.</summary>
    Task<CommandResult<PartnerEmailChange>> RefuseAsync(string token);
}

public class ChangePartnerWorkEmailCommand(
    IPartnerBusinessRepository partnerBusinessRepository,
    IPartnerMemberRepository partnerMemberRepository,
    IOrganizationUserRepository organizationUserRepository,
    IUserRepository userRepository,
    IUserService userService,
    IPartnerMailService partnerMailService,
    IDataProtectorTokenFactory<PartnerEmailChangeTokenable> tokenFactory,
    PartnerBusinessLock partnerBusinessLock,
    TimeProvider timeProvider) : IChangePartnerWorkEmailCommand
{
    public async Task<bool> NeedsAgreementAsync(User user, string newEmail) =>
        await FindAsync(user) is { } found &&
        !(found.Member.NewEmailConfirmedDate is not null && PartnerContext.IsSame(found.Member.NewEmail, newEmail));

    public async Task AskAsync(User user, string newEmail)
    {
        var (business, member) = await FindAsync(user) ??
            throw new InvalidOperationException("The user does not have a work account that the portal manages.");

        using var _ = await partnerBusinessLock.AcquireAsync(business.ExternalId);
        member = (await partnerMemberRepository.GetByIdAsync(member.Id))!;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        member.Email = user.Email.ToLowerInvariant();
        member.NewEmail = newEmail.ToLowerInvariant();
        member.NewEmailRequestedDate = now;
        member.NewEmailConfirmedDate = null;
        member.RevisionDate = now;
        await partnerMemberRepository.ReplaceAsync(member);
        await partnerMailService.SendConfirmNewEmailAsync(member, business.Name, askedByPortal: false);
    }

    public Task<CommandResult<PartnerEmailChange>> GetAsync(string token) =>
        AnswerAsync(token, (_, _) => Task.CompletedTask);

    public Task<CommandResult<PartnerEmailChange>> AgreeAsync(string token) => AnswerAsync(token, async (member, user) =>
    {
        member.NewEmailConfirmedDate = timeProvider.GetUtcNow().UtcDateTime;
        await SaveAsync(member);
        await userService.InitiateEmailChangeAsync(user, member.NewEmail!);
    });

    public Task<CommandResult<PartnerEmailChange>> RefuseAsync(string token) => AnswerAsync(token, async (member, _) =>
    {
        member.ClearNewEmail();
        await SaveAsync(member);
    });

    private async Task<CommandResult<PartnerEmailChange>> AnswerAsync(
        string token, Func<PartnerMember, User, Task> answerAsync)
    {
        if (!tokenFactory.TryUnprotect(token, out var tokenable) || !tokenable.Valid)
        {
            return new PartnerLinkExpired();
        }

        var member = await partnerMemberRepository.GetByIdAsync(tokenable.MemberId);
        var business = member is null ? null : await partnerBusinessRepository.GetByIdAsync(member.PartnerBusinessId);
        if (business is null)
        {
            return new PartnerLinkExpired();
        }

        using var _ = await partnerBusinessLock.AcquireAsync(business.ExternalId);
        member = await partnerMemberRepository.GetByIdAsync(tokenable.MemberId);
        if (member is null || !tokenable.Matches(member) || await FindUserAsync(member) is not { } user ||
            !PartnerContext.IsSame(user.Email, tokenable.CurrentEmail))
        {
            return new PartnerLinkExpired();
        }

        var change = new PartnerEmailChange(business.Name, tokenable.CurrentEmail, tokenable.NewEmail);
        await answerAsync(member, user);
        return change;
    }

    /// <summary>Null when the business has removed the person since the email was sent.</summary>
    private async Task<User?> FindUserAsync(PartnerMember member)
    {
        var organizationUser = member.OrganizationUserId is { } id
            ? await organizationUserRepository.GetByIdAsync(id)
            : null;
        return organizationUser?.UserId is { } userId ? await userRepository.GetByIdAsync(userId) : null;
    }

    private async Task<(PartnerBusiness Business, PartnerMember Member)?> FindAsync(User user)
    {
        foreach (var organizationUser in await organizationUserRepository.GetManyByUserAsync(user.Id))
        {
            var business = await partnerBusinessRepository.GetByOrganizationIdAsync(organizationUser.OrganizationId);
            if (business is null)
            {
                continue;
            }

            var member = (await partnerMemberRepository.GetManyByPartnerBusinessIdAsync(business.Id))
                .FirstOrDefault(m => m.OrganizationUserId == organizationUser.Id);
            if (member is not null)
            {
                return (business, member);
            }
        }

        return null;
    }

    private Task SaveAsync(PartnerMember member)
    {
        member.RevisionDate = timeProvider.GetUtcNow().UtcDateTime;
        return partnerMemberRepository.ReplaceAsync(member);
    }
}
