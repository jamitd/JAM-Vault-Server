using System.Net;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.Enums;
using Bit.Core.Repositories;
using Bit.Core.Services;

namespace Bit.Core.Billing.AccountPlans.Commands;

public interface IInviteFamilyCommand
{
    /// <summary>
    /// Creates a family that nobody can use yet, and emails its owner. The owner's own device creates the
    /// family's encryption key when they accept, so JAM never holds it.
    /// </summary>
    /// <returns>The family's organization.</returns>
    Task<CommandResult<Organization>> InviteAsync(string name, string ownerEmail, int members, AccountPlanTerms terms);
}

public class InviteFamilyCommand(
    IResellerClientOrganizationSignUpCommand signUpCommand,
    IUserRepository userRepository,
    IUserService userService,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    ISetAccountPlanDiscountCommand setDiscountCommand,
    TimeProvider timeProvider) : IInviteFamilyCommand
{
    private const int _maximumNameLength = 50;
    private const short _storageGb = 1;

    public async Task<CommandResult<Organization>> InviteAsync(
        string name, string ownerEmail, int members, AccountPlanTerms terms)
    {
        ownerEmail = ownerEmail.Trim().ToLowerInvariant();
        name = WebUtility.HtmlEncode(name.Trim());
        if (name.Length is 0 or > _maximumNameLength)
        {
            return new InvalidFamilyName();
        }

        if (members is < AccountPlanPrices.FamilyMembersIncluded or > AccountPlanPrices.FamilyMembersMaximum)
        {
            return new InvalidFamilySize(
                AccountPlanPrices.FamilyMembersIncluded, AccountPlanPrices.FamilyMembersMaximum);
        }

        if (!SetAccountPlanDiscountCommand.IsValid(terms.Discount))
        {
            return new InvalidDiscount();
        }

        var owner = await userRepository.GetByEmailAsync(ownerEmail);
        if (owner is not null && await userService.IsClaimedByAnyOrganizationAsync(owner.Id))
        {
            return new WorkAccount();
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var signUp = await signUpCommand.SignUpResellerClientAsync(new Organization
        {
            Name = name,
            BillingEmail = ownerEmail,
            Plan = "Families",
            PlanType = PlanType.FamiliesAnnually,
            Seats = members,
            MaxStorageGb = _storageGb,
            UsePasswordManager = true,
            UsersGetPremium = true,
            UseTotp = true,
            CreationDate = now,
            RevisionDate = now,
        }, ownerEmail);

        var saved = await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            AccountPlanType.Family, signUp.Organization.Id, terms.ValidUntil, false));
        if (saved.IsError)
        {
            return saved.AsError;
        }

        await setDiscountCommand.SetAsync(saved.AsSuccess, terms.Discount);
        return signUp.Organization;
    }
}
