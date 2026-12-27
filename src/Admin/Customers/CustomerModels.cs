using System.ComponentModel.DataAnnotations;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Models.Data.Organizations.OrganizationUsers;
using Bit.Core.Partner.Queries;
using Bit.Core.Platform.AdminActivity;

namespace Bit.Admin.Customers;

public record CustomerListModel(
    IReadOnlyList<Customer> Customers,
    string? Search,
    AccountPlanType? Plan,
    CustomerFilter Show,
    int Page,
    bool HasMore,
    DateTime Now);

public class DiscountFormModel
{
    [Range(1, 100, ErrorMessage = "Enter a discount from 1 to 100 percent.")]
    public int? PercentOff { get; set; }
    public AccountPlanDiscountDuration Duration { get; set; }

    [StringLength(200)]
    public string? Reason { get; set; }

    public AccountPlanDiscountTerms? ToTerms() =>
        PercentOff is null
            ? null
            : new AccountPlanDiscountTerms(
                PercentOff.Value, Duration, AccountPlanDiscountSource.Admin, Reason ?? string.Empty);
}

public class AddCustomerModel : DiscountFormModel
{
    [Required(ErrorMessage = "Choose a plan.")]
    public AccountPlanType? Plan { get; set; }

    [Required(ErrorMessage = "Enter their email address.")]
    [EmailAddress(ErrorMessage = "Enter a full email address.")]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(50)]
    public string? FamilyName { get; set; }
    public int Members { get; set; } = AccountPlanPrices.FamilyMembersIncluded;
    public DateOnly? LastDay { get; set; }

    public AccountPlanTerms ToPlanTerms() => new(CustomerDates.ToValidUntil(LastDay), ToTerms());
}

public class PlanFormModel
{
    /// <summary>Only used for organizations.</summary>
    public AccountPlanType? Plan { get; set; }
    public int? Seats { get; set; }
    public DateOnly? LastDay { get; set; }
}

public class FamilyFormModel
{
    [Required(ErrorMessage = "Enter a family name.")]
    [StringLength(50)]
    public string FamilyName { get; set; } = string.Empty;
    public int Members { get; set; } = AccountPlanPrices.FamilyMembersIncluded;
}

/// <summary>
/// Everything that the page of one customer shows.
/// </summary>
public class CustomerDetailsModel
{
    public required CustomerKind Kind { get; init; }
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Email { get; init; }
    public required bool Invited { get; init; }
    public required DateTime CreationDate { get; init; }
    public DateTime? InvitationSentDate { get; init; }
    public AccountPlan? Plan { get; init; }
    public AccountPlanDiscount? Discount { get; init; }
    public int? Seats { get; init; }
    public IReadOnlyList<OrganizationUserUserDetails> Members { get; init; } = [];
    public IReadOnlyList<AdminActivity> History { get; init; } = [];

    /// <summary>The customer portal keeps this business up to date, so nothing can be changed here.</summary>
    public bool ManagedByPortal { get; init; }
    public required bool CanEdit { get; init; }
    public required DateTime Now { get; init; }

    public CustomerStatus Status =>
        CustomerText.GetStatus(Plan?.Type, Plan?.ValidUntil, Plan?.SuspendedDate, Invited, Now);

    public decimal? FullPrice => Plan is null ? null : AccountPlanPrices.GetYearly(Plan.Type, Seats);
    public decimal? NextPrice =>
        Plan is null ? null : AccountPlanPrices.GetYearly(Plan.Type, Seats, Discount?.PercentOff ?? 0);
}

/// <param name="Name">Null when the target has been deleted.</param>
public record ActivityTarget(AdminActivityTargetType Type, Guid Id, string? Name);

public record ActivityLineModel(AdminActivity Activity, ActivityTarget? Target);

public record ActivityListModel(IReadOnlyList<ActivityLineModel> Lines, int Page, bool HasMore, DateTime Now);

public record OverviewModel(
    CustomerCounts Counts,
    IReadOnlyList<Customer> EndingSoon,
    IReadOnlyList<Customer> Invited,
    IReadOnlyList<PartnerWaitingDomain> WaitingDomains,
    IReadOnlyList<ActivityLineModel> Recent,
    bool CanSeeActivity,
    bool UpdateIsReady,
    DateTime Now);
