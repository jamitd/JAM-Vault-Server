using System.Net;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Platform.AdminActivity;
using Bit.Core.Repositories;

namespace Bit.Admin.Customers;

/// <summary>
/// Reads the record of changes, and looks up who each one was about. The record itself holds IDs only.
/// </summary>
public interface IActivityReader
{
    Task<IReadOnlyList<ActivityLineModel>> ReadAsync(int skip, int take);
}

public class ActivityReader(
    IAdminActivityRepository activityRepository,
    IOrganizationRepository organizationRepository,
    IUserRepository userRepository,
    IAccountInvitationRepository invitationRepository) : IActivityReader
{
    public async Task<IReadOnlyList<ActivityLineModel>> ReadAsync(int skip, int take)
    {
        var activities = await activityRepository.GetManyAsync(null, skip, take);
        var targets = new Dictionary<Guid, ActivityTarget>();
        foreach (var activity in activities.Where(a => a.TargetId.HasValue).DistinctBy(a => a.TargetId))
        {
            var id = activity.TargetId!.Value;
            targets[id] = new ActivityTarget(activity.TargetType, id, await GetNameAsync(activity.TargetType, id));
        }

        return activities
            .Select(a => new ActivityLineModel(a, a.TargetId is null ? null : targets[a.TargetId.Value]))
            .ToList();
    }

    private async Task<string?> GetNameAsync(AdminActivityTargetType type, Guid id) => type switch
    {
        AdminActivityTargetType.Organization =>
            WebUtility.HtmlDecode((await organizationRepository.GetByIdAsync(id))?.Name),
        AdminActivityTargetType.User => (await userRepository.GetByIdAsync(id))?.Email,
        AdminActivityTargetType.Invitation => (await invitationRepository.GetByIdAsync(id))?.Email,
        _ => null,
    };
}
