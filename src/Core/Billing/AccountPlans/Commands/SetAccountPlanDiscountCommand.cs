using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using OneOf.Types;

namespace Bit.Core.Billing.AccountPlans.Commands;

/// <summary>
/// The only way to give or end a discount, so that payments can be kept in step from one place.
/// </summary>
public interface ISetAccountPlanDiscountCommand
{
    /// <summary>
    /// Replaces the plan's discount, so two discounts never add up.
    /// </summary>
    /// <param name="terms">Null ends the discount.</param>
    Task<CommandResult> SetAsync(AccountPlan plan, AccountPlanDiscountTerms? terms);
}

public class SetAccountPlanDiscountCommand(
    IAccountPlanDiscountRepository discountRepository,
    TimeProvider timeProvider) : ISetAccountPlanDiscountCommand
{
    public static bool IsValid(AccountPlanDiscountTerms? terms) =>
        terms is null ||
        (terms.PercentOff is >= 1 and <= 100 &&
         Enum.IsDefined(terms.Duration) &&
         !string.IsNullOrWhiteSpace(terms.Reason) &&
         terms.Reason.Length <= 200);

    public async Task<CommandResult> SetAsync(AccountPlan plan, AccountPlanDiscountTerms? terms)
    {
        if (!IsValid(terms))
        {
            return new InvalidDiscount();
        }

        var discount = await discountRepository.GetByAccountPlanIdAsync(plan.Id);
        if (terms is null)
        {
            if (discount is not null)
            {
                await discountRepository.DeleteAsync(discount);
            }

            return new None();
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        discount ??= new AccountPlanDiscount { AccountPlanId = plan.Id, CreationDate = now };
        discount.PercentOff = (byte)terms.PercentOff;
        discount.Duration = terms.Duration;
        discount.Source = terms.Source;
        discount.Reason = terms.Reason.Trim();
        discount.RevisionDate = now;
        await discountRepository.UpsertAsync(discount);
        return new None();
    }
}
