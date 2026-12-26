using Bit.Core.Billing.AccountPlans.Models;
using Bit.Core.Partner.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Bit.Admin.Customers;

/// <summary>
/// Refuses every change to a business that the customer portal manages. The portal sends its whole record each
/// time, so it would undo a change made here.
/// </summary>
public class PortalManagedAttribute() : TypeFilterAttribute(typeof(PortalManagedFilter))
{
    private class PortalManagedFilter(
        IPartnerBusinessRepository partnerBusinessRepository,
        ITempDataDictionaryFactory tempDataFactory) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (HttpMethods.IsGet(context.HttpContext.Request.Method) ||
                !context.ActionArguments.TryGetValue("id", out var value) ||
                value is not Guid id ||
                await partnerBusinessRepository.GetByOrganizationIdAsync(id) is null)
            {
                await next();
                return;
            }

            tempDataFactory.GetTempData(context.HttpContext)["Error"] = "Change this business in the customer portal.";
            context.Result = new RedirectToActionResult(nameof(CustomersController.Details), "Customers",
                new { kind = CustomerRoutes.GetKind(CustomerKind.Organization), id });
        }
    }
}
