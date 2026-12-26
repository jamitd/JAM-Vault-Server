using System.Security.Claims;
using Bit.Core.Platform.AdminActivity;

namespace Bit.Admin.Services;

/// <summary>
/// Records who did what on the admin site.
/// </summary>
public interface IAdminActivityLogger
{
    /// <summary>
    /// Records something that the signed-in admin did.
    /// </summary>
    /// <param name="targetId">Null when it was not about one customer.</param>
    /// <param name="detail">What changed. Never put a customer's name or email address in it.</param>
    Task LogAsync(AdminActivityType type, AdminActivityTargetType targetType, Guid? targetId, string? detail = null);

    /// <summary>
    /// Records a step of signing in, before there is a signed-in admin.
    /// </summary>
    Task LogSignInAsync(AdminActivityType type, string adminEmail);
}

public class AdminActivityLogger(
    IAdminActivityRepository activityRepository,
    IHttpContextAccessor httpContextAccessor,
    TimeProvider timeProvider) : IAdminActivityLogger
{
    public Task LogAsync(
        AdminActivityType type, AdminActivityTargetType targetType, Guid? targetId, string? detail = null)
    {
        var email = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email)
            ?? throw new InvalidOperationException("Nobody is signed in.");
        return CreateAsync(new AdminActivity
        {
            AdminEmail = email,
            Type = type,
            TargetType = targetType,
            TargetId = targetId,
            Detail = detail,
        });
    }

    public Task LogSignInAsync(AdminActivityType type, string adminEmail) =>
        CreateAsync(new AdminActivity { AdminEmail = adminEmail, Type = type });

    private Task CreateAsync(AdminActivity activity)
    {
        activity.CreationDate = timeProvider.GetUtcNow().UtcDateTime;
        return activityRepository.CreateAsync(activity);
    }
}
