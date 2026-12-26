using System.Text.Json;
using System.Text.Json.Serialization;
using Bit.Core.Auth.Identity;
using Microsoft.AspNetCore;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Writes the response of the token endpoint, with the extra properties of our own validators.
/// </summary>
/// <remarks>
/// The apps expect status 400 for every error, and they show some error descriptions to the user, so OpenIddict's own
/// descriptions stay out. OpenIddict logs the responses it writes, which include tokens. It does not write this one.
/// </remarks>
internal sealed class WriteTokenResponse : IOpenIddictServerHandler<ApplyTokenResponseContext>
{
    private static readonly JsonSerializerOptions _json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // Before every handler of the host that touches the response.
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<ApplyTokenResponseContext>()
        .UseSingletonHandler<WriteTokenResponse>()
        .SetOrder(50_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(ApplyTokenResponseContext context)
    {
        var httpContext = context.Transaction.GetHttpRequest()?.HttpContext
            ?? throw new InvalidOperationException("The token request did not come in over HTTP.");
        var state = TokenRequestState.Find(context.Transaction);
        var isError = !string.IsNullOrEmpty(context.Response.Error);

        var body = isError ? CreateError(context, state) : CreateSuccess(context, state!);
        foreach (var (name, value) in state?.CustomResponse ?? new Dictionary<string, object>())
        {
            // A validator can add properties, but not replace what this service decided.
            body.TryAdd(name, value);
        }

        var response = httpContext.Response;
        response.StatusCode = isError ? StatusCodes.Status400BadRequest : StatusCodes.Status200OK;
        response.ContentType = "application/json; charset=UTF-8";
        response.Headers.CacheControl = "no-store, no-cache, max-age=0";
        response.Headers.Pragma = "no-cache";
        await response.Body.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(body, _json), httpContext.RequestAborted);
        context.HandleRequest();
    }

    private static Dictionary<string, object?> CreateError(ApplyTokenResponseContext context, TokenRequestState? state)
    {
        var body = new Dictionary<string, object?> { [OidcConstants.TokenResponse.Error] = context.Response.Error };
        if (!string.IsNullOrEmpty(state?.ErrorDescription))
        {
            body[OidcConstants.TokenResponse.ErrorDescription] = state.ErrorDescription;
        }
        return body;
    }

    private static Dictionary<string, object?> CreateSuccess(ApplyTokenResponseContext context, TokenRequestState state)
    {
        var body = new Dictionary<string, object?>
        {
            [OidcConstants.TokenResponse.AccessToken] = context.Response.AccessToken,
            [OidcConstants.TokenResponse.ExpiresIn] = state.Client.AccessTokenLifetime,
            [OidcConstants.TokenResponse.TokenType] = OidcConstants.TokenResponse.BearerTokenType,
            [OidcConstants.TokenResponse.Scope] = string.Join(' ', state.Scopes),
        };
        if (!string.IsNullOrEmpty(context.Response.RefreshToken))
        {
            body[OidcConstants.TokenResponse.RefreshToken] = context.Response.RefreshToken;
        }
        return body;
    }
}
