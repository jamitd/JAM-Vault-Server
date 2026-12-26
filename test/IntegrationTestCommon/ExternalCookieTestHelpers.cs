using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Bit.IntegrationTestCommon;

/// <summary>
/// Drives external authentication cookies through a host's registered cookie handler, so the host's
/// cookie manager, ticket data format, and session store all run exactly as they do for a real request.
/// </summary>
public static class ExternalCookieTestHelpers
{
    /// <summary>
    /// Signs <paramref name="principal"/> in to the cookie <paramref name="scheme"/> of the host that owns
    /// <paramref name="services"/>, and returns the cookie that the host writes to the response.
    /// </summary>
    public static async Task<(string Name, string Value)> SignInCookieAsync(
        IServiceProvider services,
        string scheme,
        ClaimsPrincipal principal,
        AuthenticationProperties properties)
    {
        using var scope = services.CreateScope();
        var httpContext = CreateHttpContext(scope.ServiceProvider);

        await httpContext.SignInAsync(scheme, principal, properties);

        var cookieName = GetCookieName(services, scheme);
        var cookie = SetCookieHeaderValue.ParseList(httpContext.Response.Headers.SetCookie.ToArray()!)
            .Single(c => c.Name == cookieName);
        return (cookieName, cookie.Value.ToString());
    }

    /// <summary>
    /// Authenticates the cookie <paramref name="scheme"/> of the host that owns <paramref name="services"/>
    /// against a request that carries the given cookie.
    /// </summary>
    public static async Task<AuthenticateResult> AuthenticateCookieAsync(
        IServiceProvider services,
        string scheme,
        string cookieName,
        string cookieValue)
    {
        using var scope = services.CreateScope();
        var httpContext = CreateHttpContext(scope.ServiceProvider);
        httpContext.Request.Headers.Cookie = $"{cookieName}={cookieValue}";

        return await httpContext.AuthenticateAsync(scheme);
    }

    public static string GetCookieName(IServiceProvider services, string scheme) =>
        services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme).Cookie.Name
        ?? throw new InvalidOperationException($"Cookie scheme '{scheme}' has no cookie name.");

    private static DefaultHttpContext CreateHttpContext(IServiceProvider requestServices)
    {
        var httpContext = new DefaultHttpContext { RequestServices = requestServices };
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");
        return httpContext;
    }
}
