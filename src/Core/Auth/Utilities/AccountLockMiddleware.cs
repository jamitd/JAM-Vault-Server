using Bit.Core.Auth.Repositories;
using Bit.Core.Context;
using Microsoft.AspNetCore.Http;

namespace Bit.Core.Auth.Utilities;

/// <summary>
/// Refuses requests from a locked account, whose access token would otherwise work until it expires.
/// </summary>
public class AccountLockMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext httpContext, ICurrentContext currentContext,
        IAccountLockRepository accountLockRepository)
    {
        if (currentContext.UserId is { } userId && await accountLockRepository.GetByUserIdAsync(userId) is not null)
        {
            httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next(httpContext);
    }
}
