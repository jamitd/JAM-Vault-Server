using System.Net;
using Bit.Api.Partner.Models;
using Bit.Core.AdminConsole.Utilities.v2;
using Bit.Core.Partner;
using Bit.Core.Settings;
using Bit.Core.Utilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Bit.Api.Partner.Utilities;

/// <summary>
/// Accepts calls only from the customer portal's server, and gives every error the shape the portal expects.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class PartnerApiAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
{
    private const string _requestIdKey = "PartnerRequestId";

    // This has to surround the filters that every controller gets, because they answer in Bitwarden's error shape.
    public int Order => int.MinValue;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var services = httpContext.RequestServices;
        var logger = services.GetRequiredService<ILogger<PartnerApiAttribute>>();
        var settings = services.GetRequiredService<IOptions<PartnerSettings>>().Value;
        var requestId = GetRequestId(httpContext);

        if (!settings.Enabled)
        {
            context.Result = CreateResult(httpContext, new PartnerNotFound());
            return;
        }

        var ipAddress = httpContext.GetIpAddress(services.GetRequiredService<GlobalSettings>());
        if (!IsAllowed(ipAddress, settings))
        {
            logger.LogWarning("Partner request {RequestId} came from an address that is not allowed.", requestId);
            context.Result = CreateResult(httpContext, StatusCodes.Status403Forbidden, "forbidden",
                "This address is not allowed to call JAM Vault.");
            return;
        }

        if (!context.ModelState.IsValid)
        {
            context.Result = CreateResult(httpContext, new PartnerInvalidRequest(DescribeInvalidFields(context)));
            return;
        }

        var executed = await next();
        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            logger.LogError(executed.Exception, "Partner request {RequestId} failed.", requestId);
            executed.ExceptionHandled = true;
            executed.Result = CreateResult(httpContext, StatusCodes.Status500InternalServerError, "server_error",
                "Something went wrong. Try again later.");
        }
    }

    public static IActionResult CreateResult(HttpContext httpContext, Error error) => error switch
    {
        PartnerInvalidRequest e => CreateResult(httpContext, StatusCodes.Status400BadRequest, e.Code, e.Message),
        PartnerNotFound e => CreateResult(httpContext, StatusCodes.Status404NotFound, e.Code, e.Message),
        PartnerTooManyInvitations e =>
            CreateResult(httpContext, StatusCodes.Status429TooManyRequests, e.Code, e.Message),
        PartnerError e => CreateResult(httpContext, StatusCodes.Status409Conflict, e.Code, e.Message),
        _ => throw new InvalidOperationException($"{error.GetType().Name} is not an error the portal can be told about."),
    };

    public static string GetRequestId(HttpContext httpContext)
    {
        if (httpContext.Items[_requestIdKey] is not string requestId)
        {
            requestId = $"req_{Guid.NewGuid():N}";
            httpContext.Items[_requestIdKey] = requestId;
        }

        return requestId;
    }

    private static ObjectResult CreateResult(HttpContext httpContext, int statusCode, string code, string message) =>
        new(new PartnerErrorResponseModel(new PartnerErrorBody(code, message, GetRequestId(httpContext))))
        {
            StatusCode = statusCode,
        };

    private static bool IsAllowed(string? ipAddress, PartnerSettings settings) =>
        IPAddress.TryParse(ipAddress, out var caller) &&
        settings.AllowedIpAddresses
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(allowed => IPAddress.TryParse(allowed, out var address) &&
                address.MapToIPv6().Equals(caller.MapToIPv6()));

    // Names the fields only. The parser's own messages can repeat what was sent, such as an email address.
    private static string DescribeInvalidFields(ActionExecutingContext context)
    {
        var fields = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .Select(entry => entry.Key.TrimStart('$', '.'))
            .Where(field => field.Length is > 0 and <= 64 && field.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '[' or ']'))
            .Where(field => field != "model")
            .Distinct()
            .ToList();
        return fields.Count == 0
            ? "The request is not valid, or has a field that JAM Vault does not know."
            : $"These fields are missing, wrong or unknown: {string.Join(", ", fields)}.";
    }
}
