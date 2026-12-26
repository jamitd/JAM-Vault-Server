namespace Bit.Core.Billing.AccountPlans.Models;

/// <param name="PersonalVaultIsViewOnly">
/// True when the user has at least one plan or organization and every one of them is view-only.
/// </param>
/// <param name="ViewOnlyOrganizationIds">The user's organizations that are view-only.</param>
/// <param name="WritableOrganizationIds">The user's organizations that are not restricted.</param>
public record VaultWriteAccess(
    bool PersonalVaultIsViewOnly,
    IReadOnlySet<Guid> ViewOnlyOrganizationIds,
    IReadOnlySet<Guid> WritableOrganizationIds);
