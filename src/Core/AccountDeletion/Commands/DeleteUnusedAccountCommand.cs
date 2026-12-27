using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations.Interfaces;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Platform.Push;
using Bit.Core.Repositories;
using Bit.Core.Services;
using Bit.Core.Tools.Services;
using Bit.Core.Vault.Repositories;
using Microsoft.Extensions.Logging;

namespace Bit.Core.AccountDeletion.Commands;

public interface IDeleteUnusedAccountCommand
{
    /// <summary>
    /// Deletes the account and its files. The caller decides whether it is time to. An organization that would have
    /// nobody left goes with it.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <param name="closingOrganizationId">An organization that the caller is about to delete.</param>
    /// <returns>
    /// False when the account was left alone, because it is the only owner of an organization that others are in.
    /// </returns>
    Task<bool> DeleteAsync(Guid userId, Guid? closingOrganizationId = null);
}

public class DeleteUnusedAccountCommand(
    IUserRepository userRepository,
    IOrganizationUserRepository organizationUserRepository,
    IOrganizationRepository organizationRepository,
    IOrganizationDeleteCommand organizationDeleteCommand,
    ICipherRepository cipherRepository,
    IAttachmentStorageService attachmentStorageService,
    ISendFileStorageService sendFileStorageService,
    IPushNotificationService pushNotificationService,
    IEventService eventService,
    ILogger<DeleteUnusedAccountCommand> logger) : IDeleteUnusedAccountCommand
{
    public async Task<bool> DeleteAsync(Guid userId, Guid? closingOrganizationId = null)
    {
        var user = await userRepository.GetByIdAsync(userId);
        if (user is null)
        {
            return true;
        }

        var memberships = await organizationUserRepository.GetManyByUserAsync(userId);
        var emptyOrganizations = new List<Organization>();
        foreach (var membership in memberships.Where(m => m.OrganizationId != closingOrganizationId && IsOwner(m)))
        {
            var others = (await organizationUserRepository.GetManyByOrganizationAsync(membership.OrganizationId, null))
                .Where(m => m.Id != membership.Id).ToList();
            if (others.Count == 0)
            {
                emptyOrganizations.Add((await organizationRepository.GetByIdAsync(membership.OrganizationId))!);
            }
            else if (!others.Any(IsOwner))
            {
                logger.LogWarning(
                    "Account {UserId} is due for deletion, but it is the only owner of organization {OrganizationId}.",
                    userId, membership.OrganizationId);
                return false;
            }
        }

        foreach (var organization in emptyOrganizations)
        {
            await organizationDeleteCommand.DeleteAsync(organization);
        }

        // The files come first, because there is no way to find them once the records that name them have gone.
        foreach (var cipher in await cipherRepository.GetManyByUserIdAsync(userId, withOrganizations: false))
        {
            if (!string.IsNullOrWhiteSpace(cipher.Attachments))
            {
                await attachmentStorageService.DeleteAttachmentsForCipherAsync(cipher.Id);
            }
        }

        await sendFileStorageService.DeleteFilesForUserAsync(userId);
        await userRepository.DeleteAsync(user);
        await pushNotificationService.PushLogOutAsync(userId);

        foreach (var membership in memberships.Where(m => emptyOrganizations.All(o => o.Id != m.OrganizationId)))
        {
            await eventService.LogOrganizationUserEventAsync(
                membership, EventType.OrganizationUser_Deleted, EventSystemUser.ScheduledJob);
        }

        return true;
    }

    private static bool IsOwner(OrganizationUser organizationUser) => organizationUser is
    { Type: OrganizationUserType.Owner, Status: OrganizationUserStatusType.Confirmed };
}
