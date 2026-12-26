using Bit.Core.Auth.Identity;
using Bit.Identity.IdentityServer.Protocol;

namespace Bit.Identity.IdentityServer.SignIn;

internal static class ScopeParser
{
    /// <summary>
    /// Splits a scope parameter and checks it against what the client may ask for.
    /// </summary>
    /// <param name="scope">The parameter as sent.</param>
    /// <param name="client">The client that asks.</param>
    /// <param name="allowOfflineAccess">Whether this kind of request can lead to a refresh token.</param>
    /// <param name="scopes">The requested scopes, sorted and without repeats.</param>
    /// <returns>False when the parameter is empty or too long, or when the client may not ask for all of it.</returns>
    public static bool TryParse(string? scope, Client client, bool allowOfflineAccess, out string[] scopes)
    {
        scopes = [];
        if (scope is null or { Length: 0 or > InputLimits.Scope })
        {
            return false;
        }

        scopes = Normalize(scope.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return scopes.Length > 0 && scopes.All(requested =>
            requested == OidcConstants.StandardScopes.OfflineAccess
                ? allowOfflineAccess && client.AllowOfflineAccess
                : client.AllowedScopes.Contains(requested));
    }

    /// <summary>
    /// Everything the client may ask for. Used when a token request names no scope.
    /// </summary>
    public static string[] GetAll(Client client, bool allowOfflineAccess) => Normalize(
        allowOfflineAccess && client.AllowOfflineAccess
            ? client.AllowedScopes.Append(OidcConstants.StandardScopes.OfflineAccess)
            : client.AllowedScopes);

    private static string[] Normalize(IEnumerable<string> scopes) =>
        [.. scopes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
