using Bit.Core.AdminConsole.Entities;
using Bit.Core.Exceptions;

namespace Bit.Core.Auth.MicrosoftSso;

/// <summary>
/// Saves how an organization uses Sign in with Microsoft.
/// </summary>
public interface IUpdateMicrosoftSsoCommand
{
    /// <param name="tenantId">The Microsoft tenant of the organization. Required to turn the feature on.</param>
    /// <exception cref="BadRequestException">The organization is not ready for this change.</exception>
    Task UpdateAsync(Organization organization, bool enabled, Guid? tenantId);
}
