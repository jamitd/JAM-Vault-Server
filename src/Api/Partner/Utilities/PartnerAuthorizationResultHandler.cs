using Bit.Api.Partner.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Bit.Api.Partner.Utilities;

/// <summary>
/// Gives the portal a refused token in the same shape as every other error. All other callers get the usual answer.
/// </summary>
public class PartnerAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _usual = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Succeeded || context.GetEndpoint()?.Metadata.GetMetadata<PartnerApiAttribute>() is null)
        {
            await _usual.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        var (status, code, message) = authorizeResult.Forbidden
            ? (StatusCodes.Status403Forbidden, "forbidden", "This access token cannot be used here.")
            : (StatusCodes.Status401Unauthorized, "unauthorised", "The access token is missing, wrong or out of date.");
        context.Response.StatusCode = status;
        if (!authorizeResult.Forbidden)
        {
            context.Response.Headers.WWWAuthenticate = "Bearer";
        }

        await context.Response.WriteAsJsonAsync(new PartnerErrorResponseModel(
            new PartnerErrorBody(code, message, PartnerApiAttribute.GetRequestId(context))), context.RequestAborted);
    }
}
