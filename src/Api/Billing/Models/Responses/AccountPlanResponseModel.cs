using Bit.Core.Billing.AccountPlans.Enums;
using Bit.HttpExtensions;

namespace Bit.Api.Billing.Models.Responses;

/// <summary>
/// A plan that covers the user: their own, or one belonging to an organization they are a member of.
/// </summary>
public class AccountPlanResponseModel() : ResponseModel("accountPlan")
{
    /// <summary>The organization that has the plan, or null for the user's own plan.</summary>
    public Guid? OrganizationId { get; init; }
    public AccountPlanType Type { get; init; }
    public AccountPlanState State { get; init; }

    /// <summary>Whether the plan is the user's own, or belongs to an organization they own.</summary>
    public bool IsOwner { get; init; }

    /// <summary>
    /// The moment the plan ends, or null when it has no end date. Always null unless <see cref="IsOwner"/>.
    /// </summary>
    public DateTime? ValidUntil { get; init; }
}
