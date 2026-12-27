using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Platform.AdminActivity;

namespace Bit.Admin.Customers;

/// <summary>
/// The kind of customer, as it is written in the address of their page.
/// </summary>
public static class CustomerRoutes
{
    public static string GetKind(CustomerKind kind) => kind.ToString().ToLowerInvariant();

    public static string GetKind(AdminActivityTargetType type) => GetKind(type switch
    {
        AdminActivityTargetType.Organization => CustomerKind.Organization,
        AdminActivityTargetType.User => CustomerKind.Person,
        _ => CustomerKind.Invitation,
    });
}
