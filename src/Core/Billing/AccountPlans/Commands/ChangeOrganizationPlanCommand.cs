using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.Utilities.v2.Results;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Repositories;

namespace Bit.Core.Billing.AccountPlans.Commands;

public interface IChangeOrganizationPlanCommand
{
    /// <summary>
    /// Sets an organization's plan, its number of places and its end date. A suspended plan stays suspended.
    /// </summary>
    Task<CommandResult<AccountPlan>> ChangeAsync(
        Organization organization, AccountPlanType type, int seats, DateTime? validUntil);
}

public class ChangeOrganizationPlanCommand(
    IOrganizationRepository organizationRepository,
    IAccountPlanRepository accountPlanRepository,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    TimeProvider timeProvider) : IChangeOrganizationPlanCommand
{
    private const int _maximumBusinessSeats = 100_000;

    public async Task<CommandResult<AccountPlan>> ChangeAsync(
        Organization organization, AccountPlanType type, int seats, DateTime? validUntil)
    {
        if (type == AccountPlanType.Family &&
            seats is < AccountPlanPrices.FamilyMembersIncluded or > AccountPlanPrices.FamilyMembersMaximum)
        {
            return new InvalidFamilySize(
                AccountPlanPrices.FamilyMembersIncluded, AccountPlanPrices.FamilyMembersMaximum);
        }

        if (seats is < 1 or > _maximumBusinessSeats)
        {
            return new InvalidPlaces();
        }

        if (organization.Seats != seats)
        {
            var occupied = await organizationRepository.GetOccupiedSeatCountByOrganizationIdAsync(organization.Id);
            if (occupied.Total > seats)
            {
                return new TooManyMembers(occupied.Total);
            }

            organization.Seats = seats;
            organization.RevisionDate = timeProvider.GetUtcNow().UtcDateTime;
            await organizationRepository.ReplaceAsync(organization);
        }

        var plan = await accountPlanRepository.GetByOrganizationIdAsync(organization.Id);
        return await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            type, organization.Id, validUntil, plan?.SuspendedDate is not null));
    }
}
