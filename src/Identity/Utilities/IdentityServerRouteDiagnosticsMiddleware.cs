using Bit.Identity.IdentityServer.SignIn;
using Microsoft.AspNetCore.Http.Features;

namespace Bit.Identity.Utilities;

/// <summary>
/// Tags requests handled by the endpoints of the sign-in service with the <c>http.route</c> attribute.
/// </summary>
/// <remarks>
/// The sign-in service handles its requests in middleware instead of through ASP.NET Core endpoint routing, so
/// neither the request activity nor the <c>http.server.request.duration</c> metric get a route. Tracing backends
/// that build span names from <c>http.request.method</c> and <c>http.route</c> then collapse every protocol request
/// into just its method (e.g. <c>POST</c>). Must be registered immediately before <c>UseAuthentication()</c> with
/// <see cref="MarkUnhandled"/> registered immediately after it.
/// </remarks>
public sealed class IdentityServerRouteDiagnosticsMiddleware
{
    private const string HttpRouteTag = "http.route";
    private static readonly object _unhandledKey = new();

    private readonly RequestDelegate _next;

    public IdentityServerRouteDiagnosticsMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task Invoke(HttpContext context)
    {
        var route = SignInEndpoints.All.FirstOrDefault(path => context.Request.Path == path).Value;

        await _next(context);

        // The sign-in service passes requests it does not handle down the pipeline; those aren't its routes.
        if (string.IsNullOrEmpty(route) || context.Items.ContainsKey(_unhandledKey))
        {
            return;
        }

        // Use the registered path rather than the request path to keep the attribute low cardinality.
        context.Features.Get<IHttpActivityFeature>()?.Activity.SetTag(HttpRouteTag, route);
        context.Features.Get<IHttpMetricsTagsFeature>()?.Tags.Add(new(HttpRouteTag, route));
    }

    /// <summary>
    /// Marks a request as not handled by the sign-in service. Must be registered immediately after
    /// <c>UseAuthentication()</c>.
    /// </summary>
    public static Task MarkUnhandled(HttpContext context, RequestDelegate next)
    {
        context.Items[_unhandledKey] = true;
        return next(context);
    }
}
