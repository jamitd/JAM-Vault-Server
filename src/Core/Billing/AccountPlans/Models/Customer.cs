using Bit.Core.Billing.AccountPlans.Enums;

namespace Bit.Core.Billing.AccountPlans.Models;

public enum CustomerKind : byte
{
    Organization = 0,
    Person = 1,

    /// <summary>An individual who was invited and has not created an account yet.</summary>
    Invitation = 2,
}

public enum CustomerFilter : byte
{
    All = 0,
    Invited = 1,
    EndingSoon = 2,
    ViewOnly = 3,
    NoPlan = 4,
}

/// <summary>
/// One line of the customer list. A business or a family is one customer, however many members it has.
/// </summary>
public class Customer
{
    public CustomerKind Kind { get; set; }

    /// <summary>The organization, the user or the invitation, depending on <see cref="Kind"/>.</summary>
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string Email { get; set; } = null!;
    public AccountPlanType? Type { get; set; }
    public DateTime? ValidUntil { get; set; }
    public DateTime? SuspendedDate { get; set; }
    public int? Seats { get; set; }
    public bool Invited { get; set; }
    public DateTime CreationDate { get; set; }
}

public class CustomerCounts
{
    public int Businesses { get; set; }
    public int Individuals { get; set; }
    public int Families { get; set; }
    public int NoPlan { get; set; }
    public int Invited { get; set; }
    public int ViewOnly { get; set; }
}

/// <param name="Search">Part of a name or an email address, including the addresses of members.</param>
/// <param name="EndingBefore">What <see cref="CustomerFilter.EndingSoon"/> counts as soon.</param>
public record CustomerSearch(
    string? Search, AccountPlanType? Type, CustomerFilter Filter, DateTime Now, DateTime EndingBefore, int Skip, int Take)
{
    /// <summary>Plans with days of grace become view-only when they ended before this moment.</summary>
    public DateTime GraceStart => CustomerSearchDates.GetGraceStart(Now);
}

public static class CustomerSearchDates
{
    public static DateTime GetGraceStart(DateTime now) => now.AddDays(-Entities.AccountPlan.GraceDays);
}
