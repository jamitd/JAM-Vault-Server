namespace Bit.Core.Platform.AdminActivity;

public interface IAdminActivityRepository
{
    Task CreateAsync(AdminActivity activity);

    /// <summary>
    /// Newest first.
    /// </summary>
    /// <param name="targetId">Null for every target.</param>
    Task<ICollection<AdminActivity>> GetManyAsync(Guid? targetId, int skip, int take);
}
