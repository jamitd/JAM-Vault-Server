using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Partner.Entities;
using Bit.Core.Partner.Enums;
using Bit.Core.Partner.Models;

namespace Bit.Core.Partner.Commands;

public interface ISetPartnerFamilyTermsCommand
{
    /// <summary>
    /// Gives the claim's family vault the end date and discount that go with an offer, or with the end of one. It
    /// changes the claim, which the caller must save. It can be repeated safely until then.
    /// </summary>
    Task<AccountPlanTerms> SetAsync(PartnerFamilyClaim claim, PartnerFamilyOffer offer, DateTime now);
}

public class SetPartnerFamilyTermsCommand(
    IAccountPlanRepository accountPlanRepository,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    ISetAccountPlanDiscountCommand setDiscountCommand) : ISetPartnerFamilyTermsCommand
{
    public async Task<AccountPlanTerms> SetAsync(PartnerFamilyClaim claim, PartnerFamilyOffer offer, DateTime now)
    {
        var familyId = claim.OrganizationId!.Value;
        var terms = PartnerFamilyTerms.Get(claim, offer, now);
        var plan = await accountPlanRepository.GetByOrganizationIdAsync(familyId);
        var saved = await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            AccountPlanType.Family, familyId, terms.ValidUntil, plan?.SuspendedDate is not null));
        if (saved.IsError)
        {
            throw new InvalidOperationException($"Saving a family plan failed: {saved.AsError.GetType().Name}.");
        }

        var discounted = await setDiscountCommand.SetAsync(saved.AsSuccess, terms.Discount);
        if (discounted.IsError)
        {
            throw new InvalidOperationException($"Saving a discount failed: {discounted.AsError.GetType().Name}.");
        }

        claim.Offer = offer;
        claim.EndedDate = offer == PartnerFamilyOffer.None ? now : null;
        claim.RevisionDate = now;
        return terms;
    }
}
