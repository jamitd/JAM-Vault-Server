using System.Collections.Specialized;
using Bit.Core.Auth.Identity;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Keeps the form for our own validators, and leaves OpenIddict only the parameters it needs to redeem a grant.
/// </summary>
/// <remarks>
/// OpenIddict logs the request it works with. It never gets the user name, password, client secret or assertion, so it cannot
/// log them.
/// </remarks>
internal sealed class ReadTokenRequest : IOpenIddictServerHandler<ExtractTokenRequestContext>
{
    private static readonly string[] _singleParameters =
    [
        OidcConstants.TokenRequest.GrantType,
        OidcConstants.TokenRequest.ClientId,
        OidcConstants.TokenRequest.ClientSecret,
        OidcConstants.TokenRequest.ClientAssertion,
        OidcConstants.TokenRequest.ClientAssertionType,
        OidcConstants.TokenRequest.Scope,
        OidcConstants.TokenRequest.UserName,
        OidcConstants.TokenRequest.Password,
        OidcConstants.TokenRequest.RefreshToken,
        OidcConstants.TokenRequest.Code,
        OidcConstants.TokenRequest.CodeVerifier,
        OidcConstants.TokenRequest.RedirectUri,
    ];

    // After every handler of the host that reads the request.
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ExtractTokenRequestContext>()
        .UseSingletonHandler<ReadTokenRequest>()
        .SetOrder(int.MaxValue - 100_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(ExtractTokenRequestContext context)
    {
        var httpRequest = context.Transaction.GetHttpRequest()
            ?? throw new InvalidOperationException("The token request did not come in over HTTP.");
        var posted = await httpRequest.ReadFormAsync(httpRequest.HttpContext.RequestAborted);
        if (_singleParameters.Any(name => posted[name].Count > 1))
        {
            context.Reject(OidcConstants.TokenErrors.InvalidRequest);
            return;
        }

        var form = new NameValueCollection();
        foreach (var (name, values) in posted)
        {
            foreach (var value in values)
            {
                form.Add(name, value);
            }
        }

        new TokenRequestState { Form = form, ClientSecret = context.Request?.ClientSecret }.AddTo(context.Transaction);
        context.Request = new OpenIddictRequest
        {
            GrantType = form[OidcConstants.TokenRequest.GrantType],
            ClientId = context.Request?.ClientId,
            RefreshToken = form[OidcConstants.TokenRequest.RefreshToken],
            Code = form[OidcConstants.TokenRequest.Code],
            CodeVerifier = form[OidcConstants.TokenRequest.CodeVerifier],
            RedirectUri = form[OidcConstants.TokenRequest.RedirectUri],
        };
    }
}
