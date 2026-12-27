using System.Net;
using Bit.Admin.Enums;
using Bit.Admin.Services;
using Bit.Admin.Utilities;
using Bit.Core.AdminConsole.Entities;
using Bit.Core.AdminConsole.OrganizationFeatures.Organizations.Interfaces;
using Bit.Core.AdminConsole.OrganizationFeatures.OrganizationUsers.InviteUsers;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.Billing.AccountPlans.Commands;
using Bit.Core.Billing.AccountPlans.Entities;
using Bit.Core.Billing.AccountPlans.Enums;
using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Billing.AccountPlans.Repositories;
using Bit.Core.Entities;
using Bit.Core.Enums;
using Bit.Core.Partner.Repositories;
using Bit.Core.Platform.AdminActivity;
using Bit.Core.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Admin.Customers;

/// <summary>
/// Businesses, families and individuals, and their plans. Nothing here gives JAM access to anybody's vault: new
/// customers are invited, and choose their own master password.
/// </summary>
[Authorize]
[PortalManaged]
[RequirePermission(Permission.Customer_View)]
[Route("customers")]
public class CustomersController(
    ICustomerRepository customerRepository,
    IAccountPlanRepository accountPlanRepository,
    IAccountPlanDiscountRepository discountRepository,
    IAccountInvitationRepository invitationRepository,
    IOrganizationRepository organizationRepository,
    IOrganizationUserRepository organizationUserRepository,
    IUserRepository userRepository,
    IAdminActivityRepository activityRepository,
    IPartnerBusinessRepository partnerBusinessRepository,
    IInviteIndividualCommand inviteIndividualCommand,
    IInviteFamilyCommand inviteFamilyCommand,
    IChangeOrganizationPlanCommand changeOrganizationPlanCommand,
    ISaveAccountPlanCommand saveAccountPlanCommand,
    ISetAccountPlanDiscountCommand setDiscountCommand,
    IAddFreeTimeCommand addFreeTimeCommand,
    IMoveAccountPlanCommand movePlanCommand,
    IResendOrganizationInviteCommand resendOrganizationInviteCommand,
    IOrganizationDeleteCommand organizationDeleteCommand,
    IAccessControlService accessControlService,
    IAdminActivityLogger activityLogger,
    TimeProvider timeProvider) : Controller
{
    public const int EndingSoonDays = 30;

    private const int _pageSize = 25;
    private const int _historyLength = 20;

    /// <summary>
    /// A customer, with the one record of the three that matches its kind.
    /// </summary>
    private record Target(
        CustomerKind Kind, Guid Id, Organization? Organization, User? User, AccountInvitation? Invitation,
        AccountPlan? Plan)
    {
        public AdminActivityTargetType ActivityType => Kind switch
        {
            CustomerKind.Organization => AdminActivityTargetType.Organization,
            CustomerKind.Person => AdminActivityTargetType.User,
            _ => AdminActivityTargetType.Invitation,
        };
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    [HttpGet("")]
    public async Task<IActionResult> Index(
        string? search, AccountPlanType? plan, CustomerFilter show = CustomerFilter.All, int page = 1)
    {
        page = Math.Clamp(page, 1, 10_000);
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var customers = await customerRepository.SearchAsync(new CustomerSearch(
            search, plan, show, Now, Now.AddDays(EndingSoonDays), (page - 1) * _pageSize, _pageSize + 1));

        return View(new CustomerListModel(
            customers.Take(_pageSize).ToList(), search, plan, show, page, customers.Count > _pageSize, Now));
    }

    [HttpGet("add")]
    [RequirePermission(Permission.Customer_Edit)]
    public IActionResult Add() => View(new AddCustomerModel());

    [HttpPost("add")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> Add(AddCustomerModel model)
    {
        if (model.Plan == AccountPlanType.Business)
        {
            ModelState.AddModelError(nameof(model.Plan), "Businesses are added in the customer portal.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (model.Plan == AccountPlanType.Family)
        {
            var family = await inviteFamilyCommand.InviteAsync(
                model.FamilyName ?? string.Empty, model.Email, model.Members, model.ToPlanTerms());
            return family.IsError
                ? RefuseForm(model, family.AsError)
                : await FinishAsync(AdminActivityType.CustomerInvited, CustomerKind.Organization, family.AsSuccess.Id,
                    AdminActivityTargetType.Organization, "Family",
                    "Invitation sent. They choose their own master password.");
        }

        var individual = await inviteIndividualCommand.InviteAsync(model.Email, model.ToPlanTerms());
        if (individual.IsError)
        {
            return RefuseForm(model, individual.AsError);
        }

        return individual.AsSuccess.InvitationId is { } invitationId
            ? await FinishAsync(AdminActivityType.CustomerInvited, CustomerKind.Invitation, invitationId,
                AdminActivityTargetType.Invitation, "Individual",
                "Invitation sent. They choose their own master password.")
            : await FinishAsync(AdminActivityType.PlanChanged, CustomerKind.Person, individual.AsSuccess.UserId!.Value,
                AdminActivityTargetType.User, "Individual",
                "They already had an account, so the plan was added to it. No email was sent.");
    }

    [HttpGet("{kind}/{id:guid}")]
    public async Task<IActionResult> Details(CustomerKind kind, Guid id)
    {
        var target = await FindAsync(kind, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        var history = await activityRepository.GetManyAsync(id, 0, _historyLength);
        var discount = target.Plan is null || kind == CustomerKind.Invitation
            ? null
            : await discountRepository.GetByAccountPlanIdAsync(target.Plan.Id);
        var canEdit = accessControlService.UserHasPermission(Permission.Customer_Edit);

        if (target.Organization is { } organization)
        {
            var members = await organizationUserRepository.GetManyDetailsByOrganizationAsync(id);
            var managedByPortal = await partnerBusinessRepository.GetByOrganizationIdAsync(id) is not null;
            return View(new CustomerDetailsModel
            {
                Kind = kind,
                Id = id,
                Name = WebUtility.HtmlDecode(organization.Name),
                Email = organization.BillingEmail,
                Invited = organization.Status == OrganizationStatusType.Pending,
                CreationDate = organization.CreationDate,
                Plan = target.Plan,
                Discount = discount,
                Seats = organization.Seats,
                Members = members.OrderBy(m => m.Type).ThenBy(m => m.Email).ToList(),
                History = history.ToList(),
                ManagedByPortal = managedByPortal,
                CanEdit = canEdit && !managedByPortal,
                Now = Now,
            });
        }

        if (target.User is { } user)
        {
            return View(new CustomerDetailsModel
            {
                Kind = kind,
                Id = id,
                Name = string.IsNullOrWhiteSpace(user.Name) ? user.Email : user.Name,
                Email = user.Email,
                Invited = false,
                CreationDate = user.CreationDate,
                Plan = target.Plan,
                Discount = discount,
                History = history.ToList(),
                CanEdit = canEdit,
                Now = Now,
            });
        }

        var invitation = target.Invitation!;
        return View(new CustomerDetailsModel
        {
            Kind = kind,
            Id = id,
            Name = invitation.Email,
            Email = invitation.Email,
            Invited = true,
            CreationDate = invitation.CreationDate,
            InvitationSentDate = invitation.SentDate,
            Plan = target.Plan,
            Discount = invitation.PercentOff is null
                ? null
                : new AccountPlanDiscount
                {
                    PercentOff = invitation.PercentOff.Value,
                    Duration = invitation.DiscountDuration,
                    Reason = invitation.DiscountReason ?? string.Empty,
                },
            History = history.ToList(),
            CanEdit = canEdit,
            Now = Now,
        });
    }

    [HttpPost("{kind}/{id:guid}/plan")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> ChangePlan(CustomerKind kind, Guid id, PlanFormModel model)
    {
        var target = await FindAsync(kind, id);
        if (target is null || kind == CustomerKind.Invitation)
        {
            return NotFoundCustomer();
        }

        if (!ModelState.IsValid)
        {
            return Refuse(target, GetFirstError());
        }

        var validUntil = CustomerDates.ToValidUntil(model.LastDay);
        var detail = $"ends {CustomerDates.FormatLastDay(validUntil)}";
        if (target.Organization is { } organization)
        {
            if (model.Plan is not (AccountPlanType.Business or AccountPlanType.Family))
            {
                return Refuse(target, "Choose a plan.");
            }

            var changed = await changeOrganizationPlanCommand.ChangeAsync(
                organization, model.Plan.Value, model.Seats ?? 0, validUntil);
            return changed.IsError
                ? Refuse(target, changed.AsError.Message)
                : await FinishAsync(target, AdminActivityType.PlanChanged,
                    $"{model.Plan}, {model.Seats} people, {detail}", "Plan saved.");
        }

        if (target.Plan is null)
        {
            var given = await inviteIndividualCommand.InviteAsync(
                target.User!.Email, new AccountPlanTerms(validUntil, null));
            if (given.IsError)
            {
                return Refuse(target, given.AsError.Message);
            }
        }
        else
        {
            await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
                AccountPlanType.Individual, id, validUntil, target.Plan.SuspendedDate.HasValue));
        }

        return await FinishAsync(target, AdminActivityType.PlanChanged, $"Individual, {detail}", "Plan saved.");
    }

    [HttpPost("{kind}/{id:guid}/discount")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> SetDiscount(CustomerKind kind, Guid id, DiscountFormModel model)
    {
        var target = await FindWithPlanAsync(kind, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        if (!ModelState.IsValid || model.PercentOff is null)
        {
            return Refuse(target, "Enter a discount from 1 to 100 percent.");
        }

        var result = await setDiscountCommand.SetAsync(target.Plan!, model.ToTerms());

        // The reason stays with the discount. It is free text, so it could name somebody.
        return result.IsError
            ? Refuse(target, result.AsError.Message)
            : await FinishAsync(target, AdminActivityType.DiscountSet,
                CustomerText.GetDiscount(model.PercentOff.Value, model.Duration), "Discount saved.");
    }

    [HttpPost("{kind}/{id:guid}/remove-discount")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> RemoveDiscount(CustomerKind kind, Guid id)
    {
        var target = await FindWithPlanAsync(kind, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        await setDiscountCommand.SetAsync(target.Plan!, null);
        return await FinishAsync(target, AdminActivityType.DiscountRemoved, null, "Discount removed.");
    }

    [HttpPost("{kind}/{id:guid}/free-time")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> AddFreeTime(CustomerKind kind, Guid id, int days)
    {
        var target = await FindWithPlanAsync(kind, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        var result = await addFreeTimeCommand.AddAsync(target.Plan!, days);
        return result.IsError
            ? Refuse(target, result.AsError.Message)
            : await FinishAsync(target, AdminActivityType.FreeTimeAdded, $"{days} days",
                $"{days} free days added. The plan now ends on " +
                $"{CustomerDates.FormatLastDay(result.AsSuccess.ValidUntil)}.");
    }

    [HttpPost("{kind}/{id:guid}/suspend")]
    [RequirePermission(Permission.Customer_Edit)]
    public Task<IActionResult> Suspend(CustomerKind kind, Guid id) => SetSuspendedAsync(kind, id, true);

    [HttpPost("{kind}/{id:guid}/resume")]
    [RequirePermission(Permission.Customer_Edit)]
    public Task<IActionResult> Resume(CustomerKind kind, Guid id) => SetSuspendedAsync(kind, id, false);

    [HttpPost("person/{id:guid}/move-to-family")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> MoveToFamily(Guid id, FamilyFormModel model)
    {
        var target = await FindWithPlanAsync(CustomerKind.Person, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        if (!ModelState.IsValid)
        {
            return Refuse(target, GetFirstError());
        }

        var result = await movePlanCommand.ToFamilyAsync(
            target.User!, target.Plan!, model.FamilyName, model.Members);
        if (result.IsError)
        {
            return Refuse(target, result.AsError.Message);
        }

        await activityLogger.LogAsync(AdminActivityType.MovedToFamily, target.ActivityType, id);
        return await FinishAsync(AdminActivityType.CustomerInvited, CustomerKind.Organization, result.AsSuccess.Id,
            AdminActivityTargetType.Organization, "Family",
            "Family created. They have been emailed a link to set it up, and their individual plan ends within " +
            $"{MoveAccountPlanCommand.DaysOldPlanStays} days.");
    }

    [HttpPost("organization/{id:guid}/move-to-individual")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> MoveToIndividual(Guid id)
    {
        var target = await FindWithPlanAsync(CustomerKind.Organization, id);
        if (target?.Plan?.Type != AccountPlanType.Family)
        {
            return NotFoundCustomer();
        }

        var result = await movePlanCommand.ToIndividualAsync(target.Organization!, target.Plan);
        if (result.IsError)
        {
            return Refuse(target, result.AsError.Message);
        }

        await activityLogger.LogAsync(AdminActivityType.MovedToIndividual, target.ActivityType, id);
        return await FinishAsync(AdminActivityType.PlanChanged, CustomerKind.Person, result.AsSuccess,
            AdminActivityTargetType.User, "Individual",
            "The owner now has an individual plan. The family ends within " +
            $"{MoveAccountPlanCommand.DaysOldPlanStays} days.");
    }

    [HttpPost("{kind}/{id:guid}/resend")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> Resend(CustomerKind kind, Guid id)
    {
        var target = await FindInvitedAsync(kind, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        if (target.Invitation is not null)
        {
            var result = await inviteIndividualCommand.ResendAsync(target.Invitation);
            return result.AsSuccess.UserId is { } userId
                ? await FinishAsync(AdminActivityType.PlanChanged, CustomerKind.Person, userId,
                    AdminActivityTargetType.User, "Individual", "They had already joined, so the plan was added.")
                : await FinishAsync(target, AdminActivityType.InvitationResent, null, "Invitation sent again.");
        }

        var owners = await organizationUserRepository.GetManyByOrganizationAsync(id, OrganizationUserType.Owner);
        foreach (var owner in owners.Where(o => o.Status == OrganizationUserStatusType.Invited))
        {
            await resendOrganizationInviteCommand.ResendInviteAsync(
                id, null, owner.Id, initOrganization: true, EventSystemUser.BitwardenPortal);
        }

        return await FinishAsync(target, AdminActivityType.InvitationResent, null, "Invitation sent again.");
    }

    [HttpPost("{kind}/{id:guid}/cancel")]
    [RequirePermission(Permission.Customer_Edit)]
    public async Task<IActionResult> Cancel(CustomerKind kind, Guid id)
    {
        var target = await FindInvitedAsync(kind, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        if (target.Invitation is not null)
        {
            await invitationRepository.DeleteAsync(target.Invitation);
        }
        else
        {
            // Nobody has set the organization up, so there is no vault in it to lose.
            await organizationDeleteCommand.DeleteAsync(target.Organization!);
        }

        await activityLogger.LogAsync(AdminActivityType.InvitationCancelled, target.ActivityType, id);
        TempData["Success"] = "Invitation cancelled. The link in the email no longer works.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SetSuspendedAsync(CustomerKind kind, Guid id, bool suspended)
    {
        var target = await FindWithPlanAsync(kind, id);
        if (target is null)
        {
            return NotFoundCustomer();
        }

        await saveAccountPlanCommand.SaveAsync(new SaveAccountPlanRequest(
            target.Plan!.Type, id, target.Plan.ValidUntil, suspended));
        return suspended
            ? await FinishAsync(target, AdminActivityType.PlanSuspended, null,
                "Suspended. They can still view and export their passwords.")
            : await FinishAsync(target, AdminActivityType.PlanResumed, null, "The suspension has ended.");
    }

    private async Task<Target?> FindAsync(CustomerKind kind, Guid id)
    {
        switch (kind)
        {
            case CustomerKind.Organization:
                var organization = await organizationRepository.GetByIdAsync(id);
                return organization is null
                    ? null
                    : new Target(kind, id, organization, null, null,
                        await accountPlanRepository.GetByOrganizationIdAsync(id));
            case CustomerKind.Person:
                var user = await userRepository.GetByIdAsync(id);
                return user is null
                    ? null
                    : new Target(kind, id, null, user, null, await accountPlanRepository.GetByUserIdAsync(id));
            case CustomerKind.Invitation:
                var invitation = await invitationRepository.GetByIdAsync(id);
                return invitation is null
                    ? null
                    : new Target(kind, id, null, null, invitation, new AccountPlan
                    {
                        Type = AccountPlanType.Individual,
                        ValidUntil = invitation.ValidUntil,
                    });
            default:
                return null;
        }
    }

    private async Task<Target?> FindWithPlanAsync(CustomerKind kind, Guid id)
    {
        var target = await FindAsync(kind, id);
        return kind == CustomerKind.Invitation || target?.Plan is null ? null : target;
    }

    private async Task<Target?> FindInvitedAsync(CustomerKind kind, Guid id)
    {
        var target = await FindAsync(kind, id);
        return target?.Invitation is not null || target?.Organization?.Status == OrganizationStatusType.Pending
            ? target
            : null;
    }

    private Task<IActionResult> FinishAsync(Target target, AdminActivityType type, string? detail, string message) =>
        FinishAsync(type, target.Kind, target.Id, target.ActivityType, detail, message);

    private async Task<IActionResult> FinishAsync(AdminActivityType type, CustomerKind kind, Guid id,
        AdminActivityTargetType activityType, string? detail, string message)
    {
        await activityLogger.LogAsync(type, activityType, id, detail);
        TempData["Success"] = message;
        return RedirectToDetails(kind, id);
    }

    private RedirectToActionResult Refuse(Target target, string message)
    {
        TempData["Error"] = message;
        return RedirectToDetails(target.Kind, target.Id);
    }

    private ViewResult RefuseForm(AddCustomerModel model, Error error)
    {
        ModelState.AddModelError(string.Empty, error.Message);
        return View(nameof(Add), model);
    }

    private RedirectToActionResult NotFoundCustomer()
    {
        TempData["Error"] = "That customer is no longer here, or this cannot be done for them.";
        return RedirectToAction(nameof(Index));
    }

    private RedirectToActionResult RedirectToDetails(CustomerKind kind, Guid id) =>
        RedirectToAction(nameof(Details), new { kind = CustomerRoutes.GetKind(kind), id });

    private string GetFirstError() =>
        ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).First();
}
