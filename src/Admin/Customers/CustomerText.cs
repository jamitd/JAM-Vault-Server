using System.Globalization;
using System.Net;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Platform.AdminActivity;

namespace Bit.Admin.Customers;

/// <param name="Style">The end of a "status-" class in the style sheet.</param>
public record CustomerStatus(string Label, string Style);

/// <summary>
/// The words that the customer pages share.
/// </summary>
public static class CustomerText
{
    public static string GetName(Customer customer) =>
        string.IsNullOrWhiteSpace(customer.Name) ? customer.Email : WebUtility.HtmlDecode(customer.Name);

    public static string GetPlan(AccountPlanType? type) => type?.ToString() ?? "No plan";

    public static CustomerStatus GetStatus(
        AccountPlanType? type, DateTime? validUntil, DateTime? suspendedDate, bool invited, DateTime now)
    {
        if (suspendedDate.HasValue)
        {
            return new CustomerStatus("Suspended", "viewonly");
        }

        if (type is null)
        {
            return new CustomerStatus(invited ? "Invited" : "No plan", "none");
        }

        return AccountPlan.CalculateState(type.Value, validUntil, suspendedDate, now) switch
        {
            AccountPlanState.ViewOnly => new CustomerStatus("View only", "viewonly"),
            _ when invited => new CustomerStatus("Invited", "none"),
            AccountPlanState.Grace => new CustomerStatus("Ended, days of grace", "grace"),
            _ => new CustomerStatus("Active", "active"),
        };
    }

    public static string GetPrice(decimal price) => $"£{price.ToString("0.00", CultureInfo.InvariantCulture)}";

    public static string GetDiscount(int percentOff, AccountPlanDiscountDuration duration) =>
        duration == AccountPlanDiscountDuration.EveryPayment
            ? $"{percentOff}% off every payment"
            : $"{percentOff}% off the next payment";

    public static string GetActivity(AdminActivity activity) => activity.Type switch
    {
        AdminActivityType.SignedIn => "Signed in",
        AdminActivityType.TwoStepSetUp => "Set up an authenticator app",
        AdminActivityType.RecoveryCodeUsed => "Used a recovery code",
        AdminActivityType.TwoStepLocked => "Locked out after wrong codes",
        AdminActivityType.CustomerInvited => "Added the customer",
        AdminActivityType.InvitationResent => "Sent the invitation again",
        AdminActivityType.InvitationCancelled => "Cancelled the invitation",
        AdminActivityType.PlanChanged => "Changed the plan",
        AdminActivityType.DiscountSet => "Gave a discount",
        AdminActivityType.DiscountRemoved => "Removed the discount",
        AdminActivityType.DomainConfirmed => "Confirmed a domain",
        AdminActivityType.PortalRequestApproved => "Approved a customer portal request",
        AdminActivityType.FreeTimeAdded => "Added free time",
        AdminActivityType.PlanSuspended => "Suspended the plan",
        AdminActivityType.PlanResumed => "Ended the suspension",
        AdminActivityType.MovedToFamily => "Moved to a family plan",
        AdminActivityType.MovedToIndividual => "Moved to an individual plan",
        AdminActivityType.AccountChanged => "Changed the account",
        AdminActivityType.AccountDeleted => "Deleted the account",
        AdminActivityType.ServerUpdateCheckRequested => "Checked for server updates",
        AdminActivityType.ServerUpdateRequested => "Started a server update",
        _ => activity.Type.ToString(),
    };
}
