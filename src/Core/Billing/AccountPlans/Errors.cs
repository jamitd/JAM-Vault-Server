using Bit.Core.AdminConsole.Utilities.v2;

namespace Bit.Core.Billing.AccountPlans;

public record InvalidDiscount()
    : BadRequestError("Enter a discount from 1 to 100 percent, and a reason of up to 200 characters.");
public record InvalidFamilySize(int Minimum, int Maximum)
    : BadRequestError($"A family can have from {Minimum} to {Maximum} people.");
public record TooManyMembers(int Members)
    : BadRequestError($"{Members} people already have a place, so the plan cannot have fewer.");
public record InvalidPlaces() : BadRequestError("Enter how many people the plan is for.");
public record NoSingleOwner()
    : BadRequestError("This only works for a family with exactly one owner who has joined.");
public record InvalidFamilyName() : BadRequestError("Enter a family name of up to 50 characters.");
public record InvalidFreeTime() : BadRequestError("Free time must be from 1 to 730 days.");
public record PlanHasNoEndDate() : BadRequestError("This plan has no end date, so there is nothing to extend.");
public record AlreadyInvited() : BadRequestError("This person already has an invitation.");
public record AlreadyHasPlan() : BadRequestError("This person already has a plan. Search for their email to change it.");
public record WorkAccount()
    : BadRequestError("This is a work account that belongs to a business. Use the person's own email address.");
