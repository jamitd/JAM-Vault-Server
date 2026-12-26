using System.Collections.Specialized;
using Bit.Core.Auth.Identity;
using Bit.Identity.IdentityServer.Protocol;
using Microsoft.AspNetCore.WebUtilities;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// A request to the authorize endpoint that is safe to act on.
/// </summary>
/// <param name="Client">The app that asks.</param>
/// <param name="RedirectUri">Where the code goes. It is one of the addresses registered for the client.</param>
/// <param name="Scopes">What the app asks for.</param>
/// <param name="Parameters">Everything the app sent, including parameters of our own.</param>
public record AuthorizationRequest(
    Client Client,
    string RedirectUri,
    IReadOnlyList<string> Scopes,
    NameValueCollection Parameters);

public record AuthorizationRequestValidationResult(AuthorizationRequest? Request, string? Error);

public interface IAuthorizationRequestValidator
{
    Task<AuthorizationRequestValidationResult> ValidateAsync(NameValueCollection parameters, CancellationToken ct);

    /// <summary>
    /// Reads the authorization request that a return address leads back to.
    /// </summary>
    /// <returns>
    /// Null unless <paramref name="returnUrl"/> is the authorize endpoint of this server, with a valid request. So a
    /// result also means that it is safe to send the browser to <paramref name="returnUrl"/>.
    /// </returns>
    Task<AuthorizationRequest?> ReadReturnUrlAsync(string? returnUrl, PathString pathBase, CancellationToken ct);
}

/// <inheritdoc/>
public class AuthorizationRequestValidator(IClientStore clientStore) : IAuthorizationRequestValidator
{
    private const string CodeResponseType = "code";

    public async Task<AuthorizationRequestValidationResult> ValidateAsync(NameValueCollection parameters,
        CancellationToken ct)
    {
        var clientId = parameters["client_id"];
        if (clientId is null or { Length: 0 or > InputLimits.ClientId })
        {
            return Invalid(OidcConstants.TokenErrors.InvalidRequest);
        }

        var client = await clientStore.FindClientByIdAsync(clientId, ct);
        if (client is not { Enabled: true }
            || !client.AllowedGrantTypes.Contains(OidcConstants.GrantTypes.AuthorizationCode))
        {
            return Invalid(OidcConstants.TokenErrors.UnauthorizedClient);
        }

        var redirectUri = parameters["redirect_uri"];
        if (redirectUri is null or { Length: 0 or > InputLimits.RedirectUri }
            || !client.RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
        {
            return Invalid(OidcConstants.TokenErrors.InvalidRequest);
        }

        if (parameters["response_type"] != CodeResponseType)
        {
            return Invalid("unsupported_response_type");
        }

        if (!ScopeParser.TryParse(parameters["scope"], client, allowOfflineAccess: true, out var scopes))
        {
            return Invalid(OidcConstants.TokenErrors.InvalidScope);
        }

        // Without a challenge, or with a plain one, whoever intercepts the redirect could redeem the code.
        if (parameters["code_challenge_method"] != OidcConstants.CodeChallengeMethods.Sha256
            || parameters["code_challenge"] is not
            {
                Length: >= InputLimits.CodeVerifierMinimum and <= InputLimits.CodeVerifierMaximum,
            })
        {
            return Invalid(OidcConstants.TokenErrors.InvalidRequest);
        }

        return new AuthorizationRequestValidationResult(
            new AuthorizationRequest(client, redirectUri, scopes, parameters), null);
    }

    public async Task<AuthorizationRequest?> ReadReturnUrlAsync(string? returnUrl, PathString pathBase,
        CancellationToken ct)
    {
        var queryStart = returnUrl?.IndexOf('?') ?? -1;
        if (queryStart < 0)
        {
            return null;
        }

        var path = returnUrl![..queryStart];
        if (path != pathBase + SignInEndpoints.Authorize && path != pathBase + SignInEndpoints.AuthorizeCallback)
        {
            return null;
        }

        var parameters = new NameValueCollection();
        foreach (var (name, values) in QueryHelpers.ParseQuery(returnUrl[queryStart..]))
        {
            foreach (var value in values)
            {
                parameters.Add(name, value);
            }
        }
        return (await ValidateAsync(parameters, ct)).Request;
    }

    private static AuthorizationRequestValidationResult Invalid(string error) => new(null, error);
}
