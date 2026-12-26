using System.Collections.Specialized;
using System.Security.Claims;
using Bit.Core.Auth.Models.Data;
using Bit.Identity.IdentityServer.Protocol;
using OpenIddict.Server;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// What the handlers of one token request pass on to each other.
/// </summary>
internal sealed class TokenRequestState
{
    /// <inheritdoc cref="ValidatedTokenRequest.Raw"/>
    public required NameValueCollection Form { get; init; }
    public string? ClientSecret { get; init; }
    public Client Client { get; set; } = null!;
    public string[] Scopes { get; set; } = [];

    /// <summary>
    /// The stored grant that the request redeems. Null when it redeems none.
    /// </summary>
    public IGrant? RedeemedGrant { get; set; }
    public IReadOnlyCollection<Claim> AccessTokenClaims { get; set; } = [];

    /// <summary>
    /// The error description of one of our own validators. OpenIddict's own descriptions are not sent to the apps.
    /// </summary>
    public string? ErrorDescription { get; set; }

    /// <inheritdoc cref="GrantValidationResult.CustomResponse"/>
    public IReadOnlyDictionary<string, object>? CustomResponse { get; set; }

    /// <summary>
    /// The state of the token request of <paramref name="transaction"/>. Null for every other request, and for a
    /// token request that could not even be read.
    /// </summary>
    public static TokenRequestState? Find(OpenIddictServerTransaction transaction) =>
        transaction.GetProperty<TokenRequestState>(typeof(TokenRequestState).FullName!);

    public static TokenRequestState Get(OpenIddictServerTransaction transaction) => Find(transaction)
        ?? throw new InvalidOperationException("The token request was not read.");

    public void AddTo(OpenIddictServerTransaction transaction) =>
        transaction.SetProperty(typeof(TokenRequestState).FullName!, this);
}
