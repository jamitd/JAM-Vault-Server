using System.Collections.Specialized;
using System.Security.Claims;
using Bit.Core.Auth.Identity;

namespace Bit.Identity.IdentityServer.Protocol;

/// <summary>
/// A token request whose client, grant type and scopes are already checked.
/// </summary>
public class ValidatedTokenRequest
{
    /// <summary>
    /// The form as the app sent it. It holds passwords, tokens and codes, so never log it.
    /// </summary>
    public NameValueCollection Raw { get; set; } = [];
    public string GrantType { get; set; } = null!;
    public string ClientId { get; set; } = null!;
    public Client Client { get; set; } = null!;

    /// <summary>
    /// Claims about the client that the access token carries.
    /// </summary>
    public ICollection<Claim> ClientClaims { get; set; } = [];

    /// <summary>
    /// Who is signing in. Null for client credentials.
    /// </summary>
    public ClaimsPrincipal? Subject { get; set; }
}

public class ValidationResult
{
    public bool IsError { get; set; } = true;
    public string? Error { get; set; }
    public string? ErrorDescription { get; set; }
}

public enum TokenRequestErrors
{
    InvalidRequest,
    InvalidGrant,
}

/// <summary>
/// What a grant validator decided: who signed in, or why they may not.
/// </summary>
public class GrantValidationResult : ValidationResult
{
    private const string LocalIdentityProvider = "local";

    public GrantValidationResult() { }

    /// <summary>
    /// Refuses the grant.
    /// </summary>
    public GrantValidationResult(TokenRequestErrors error, string? errorDescription = null,
        Dictionary<string, object>? customResponse = null)
    {
        Error = error switch
        {
            TokenRequestErrors.InvalidRequest => OidcConstants.TokenErrors.InvalidRequest,
            TokenRequestErrors.InvalidGrant => OidcConstants.TokenErrors.InvalidGrant,
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, "The error is not known."),
        };
        ErrorDescription = errorDescription;
        CustomResponse = customResponse;
    }

    /// <summary>
    /// Accepts the grant for <paramref name="subject"/>.
    /// </summary>
    public GrantValidationResult(string subject, string authenticationMethod, IEnumerable<Claim>? claims = null,
        string identityProvider = LocalIdentityProvider, Dictionary<string, object>? customResponse = null)
    {
        IsError = false;
        CustomResponse = customResponse;
        Subject = SubjectPrincipal.Create(
        [
            new Claim(JwtClaimTypes.Subject, subject),
            new Claim(JwtClaimTypes.AuthenticationMethod, authenticationMethod),
            new Claim(JwtClaimTypes.IdentityProvider, identityProvider),
            SubjectPrincipal.AuthenticationTime(DateTimeOffset.UtcNow),
            .. claims ?? [],
        ]);
    }

    public ClaimsPrincipal? Subject { get; set; }

    /// <summary>
    /// Extra properties for the body of the response.
    /// </summary>
    public Dictionary<string, object>? CustomResponse { get; set; }
}

public class ResourceOwnerPasswordValidationContext
{
    public string UserName { get; set; } = null!;
    public string Password { get; set; } = null!;
    public ValidatedTokenRequest Request { get; set; } = null!;
    public GrantValidationResult Result { get; set; } = new(TokenRequestErrors.InvalidGrant);
}

public interface IResourceOwnerPasswordValidator
{
    Task ValidateAsync(ResourceOwnerPasswordValidationContext context, CancellationToken ct);
}

public class ExtensionGrantValidationContext
{
    public ValidatedTokenRequest Request { get; set; } = null!;
    public GrantValidationResult Result { get; set; } = new(TokenRequestErrors.InvalidGrant);
}

/// <summary>
/// Validates one grant type that OAuth 2.0 does not define.
/// </summary>
public interface IExtensionGrantValidator
{
    string GrantType { get; }
    Task ValidateAsync(ExtensionGrantValidationContext context, CancellationToken ct);
}

public class TokenRequestValidationResult : ValidationResult
{
    public TokenRequestValidationResult(ValidatedTokenRequest validatedRequest,
        Dictionary<string, object>? customResponse = null)
    {
        IsError = false;
        ValidatedRequest = validatedRequest;
        CustomResponse = customResponse;
    }

    public ValidatedTokenRequest ValidatedRequest { get; }

    /// <inheritdoc cref="GrantValidationResult.CustomResponse"/>
    public Dictionary<string, object>? CustomResponse { get; set; }
}

public class CustomTokenRequestValidationContext
{
    public TokenRequestValidationResult? Result { get; set; }
}

/// <summary>
/// Has the last word on every token request, after its grant is accepted and before a token is issued.
/// </summary>
public interface ICustomTokenRequestValidator
{
    Task ValidateAsync(CustomTokenRequestValidationContext context, CancellationToken ct);
}
