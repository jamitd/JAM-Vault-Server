using System.Collections.Specialized;
using Bit.Core.Auth.Identity;
using Bit.Core.Auth.IdentityServer;
using Bit.Identity.IdentityServer.Protocol;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Refuses an authorization request that <see cref="IAuthorizationRequestValidator"/> does not accept. The browser then
/// stays on this server, because a redirect could go to an attacker.
/// </summary>
internal sealed class ValidateAuthorizationRequest(IAuthorizationRequestValidator validator)
    : IOpenIddictServerHandler<ValidateAuthorizationRequestContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ValidateAuthorizationRequestContext>()
        .UseScopedHandler<ValidateAuthorizationRequest>()
        .SetOrder(int.MinValue + 50_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(ValidateAuthorizationRequestContext context)
    {
        // Validate what OpenIddict goes on to use. It has no single value for a parameter that was sent twice.
        var parameters = new NameValueCollection();
        foreach (var (name, value) in context.Request.GetParameters())
        {
            parameters.Add(name, (string?)value);
        }

        var result = await validator.ValidateAsync(parameters, context.CancellationToken);
        if (result.Request is null)
        {
            context.Reject(result.Error!);
            return;
        }

        context.Request.ClientId = result.Request.Client.ClientId;
        context.Transaction.SetProperty(typeof(AuthorizationRequest).FullName!, result.Request);
    }
}

/// <summary>
/// Gives a code to a user who just signed in, and sends everyone else to the login page.
/// </summary>
internal sealed class HandleAuthorizationRequest : IOpenIddictServerHandler<HandleAuthorizationRequestContext>
{
    private const string LoginPath = "/sso/Login";

    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<HandleAuthorizationRequestContext>()
        .UseSingletonHandler<HandleAuthorizationRequest>()
        .SetOrder(OpenIddictServerHandlers.Authentication.AttachPrincipal.Descriptor.Order + 1_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(HandleAuthorizationRequestContext context)
    {
        var httpRequest = context.Transaction.GetHttpRequest()
            ?? throw new InvalidOperationException("The authorization request did not come in over HTTP.");
        var request = context.Transaction.GetProperty<AuthorizationRequest>(typeof(AuthorizationRequest).FullName!)
            ?? throw new InvalidOperationException("The authorization request was not validated.");

        var login = await httpRequest.HttpContext.AuthenticateAsync(AuthenticationSchemes.IdentityLoginCookie);
        // The callback comes straight from the login page, so it does not ask for the login again.
        var mustLogIn = context.Request.HasPromptValue(OpenIddictConstants.PromptValues.Login)
            && httpRequest.Path != SignInEndpoints.AuthorizeCallback;
        if (login.Principal?.FindFirst(JwtClaimTypes.Subject) is not null && !mustLogIn)
        {
            context.SignIn(SubjectPrincipal.Create(login.Principal.Claims)
                .SetScopes(request.Scopes)
                .SetPresenters(request.Client.ClientId));
            return;
        }

        if (context.Request.HasPromptValue(OpenIddictConstants.PromptValues.None))
        {
            context.Reject(OpenIddictConstants.Errors.LoginRequired);
            return;
        }

        var parameters = request.Parameters.AllKeys.Select(name =>
            KeyValuePair.Create(name!, request.Parameters[name]));
        var returnUrl = httpRequest.PathBase + SignInEndpoints.AuthorizeCallback + QueryString.Create(parameters);
        httpRequest.HttpContext.Response.Redirect(
            httpRequest.PathBase + LoginPath + QueryString.Create("ReturnUrl", returnUrl));
        context.HandleRequest();
    }
}

/// <summary>
/// Names the issuer in the redirect back to the app, spelled as in access tokens and the configuration document.
/// </summary>
internal sealed class SetAuthorizationResponseIssuer : IOpenIddictServerHandler<ApplyAuthorizationResponseContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ApplyAuthorizationResponseContext>()
        .UseSingletonHandler<SetAuthorizationResponseIssuer>()
        .SetOrder(OpenIddictServerHandlers.Authentication.AttachIssuer.Descriptor.Order - 500)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public ValueTask HandleAsync(ApplyAuthorizationResponseContext context)
    {
        if (!string.IsNullOrEmpty(context.RedirectUri))
        {
            context.Response.Iss = IssuerFormat.WithoutTrailingSlash(context.Options.Issuer!);
        }
        return ValueTask.CompletedTask;
    }
}
