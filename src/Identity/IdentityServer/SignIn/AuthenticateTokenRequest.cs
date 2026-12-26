using System.Security.Claims;
using Bit.Core.Auth.Identity;
using Bit.Identity.IdentityServer.Protocol;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Bit.Identity.IdentityServer.SignIn;

/// <summary>
/// Decides who signs in: runs the validator of the grant type, or takes the user from the redeemed grant, and then
/// gives <see cref="ICustomTokenRequestValidator"/> the last word.
/// </summary>
internal sealed class AuthenticateTokenRequest(
    IResourceOwnerPasswordValidator passwordValidator,
    IEnumerable<IExtensionGrantValidator> extensionGrantValidators,
    ICustomTokenRequestValidator customTokenRequestValidator,
    IProfileService profileService,
    AccessTokenClaimsFactory accessTokenClaimsFactory,
    ILogger<AuthenticateTokenRequest> logger) : IOpenIddictServerHandler<HandleTokenRequestContext>
{
    private const string InvalidPasswordDescription = "invalid_username_or_password";

    public static OpenIddictServerHandlerDescriptor Descriptor { get; } = OpenIddictServerHandlerDescriptor
        .CreateBuilder<HandleTokenRequestContext>()
        .UseScopedHandler<AuthenticateTokenRequest>()
        .SetOrder(OpenIddictServerHandlers.Exchange.AttachPrincipal.Descriptor.Order + 1_000)
        .SetType(OpenIddictServerHandlerType.Custom)
        .Build();

    public async ValueTask HandleAsync(HandleTokenRequestContext context)
    {
        var state = TokenRequestState.Get(context.Transaction);
        var redeemed = context.Principal;
        var request = new ValidatedTokenRequest
        {
            Raw = state.Form,
            GrantType = context.Request.GrantType!,
            ClientId = state.Client.ClientId,
            Client = state.Client,
            ClientClaims = [.. state.Client.Claims.Select(c => new Claim(c.Type, c.Value, c.ValueType))],
        };

        var grant = await ValidateGrantAsync(request, redeemed, context.CancellationToken);
        if (grant.IsError)
        {
            Reject(context, state, grant, grant.CustomResponse);
            return;
        }

        request.Subject = grant.Subject;
        if (request.Subject is not null && !await IsActiveAsync(request, context.CancellationToken))
        {
            context.Reject(OidcConstants.TokenErrors.InvalidGrant);
            return;
        }

        var result = new TokenRequestValidationResult(request, grant.CustomResponse);
        await customTokenRequestValidator.ValidateAsync(
            new CustomTokenRequestValidationContext { Result = result }, context.CancellationToken);
        if (result.IsError)
        {
            Reject(context, state, result, result.CustomResponse);
            return;
        }

        if (redeemed is not null)
        {
            state.Scopes = [.. redeemed.GetScopes().Order(StringComparer.Ordinal)];
        }
        state.CustomResponse = result.CustomResponse;
        state.AccessTokenClaims =
            await accessTokenClaimsFactory.CreateAsync(request, state.Scopes, context.CancellationToken);
        context.Principal = CreatePrincipal(request, state.Scopes);
    }

    private async Task<GrantValidationResult> ValidateGrantAsync(ValidatedTokenRequest request,
        ClaimsPrincipal? redeemed, CancellationToken ct)
    {
        switch (request.GrantType)
        {
            case OidcConstants.GrantTypes.ClientCredentials:
                // The client already proved who it is.
                return new GrantValidationResult { IsError = false };

            case OidcConstants.GrantTypes.AuthorizationCode or OidcConstants.GrantTypes.RefreshToken:
                return new GrantValidationResult
                {
                    IsError = false,
                    Subject = SubjectPrincipal.Create(redeemed!.Claims.Where(claim =>
                        !claim.Type.StartsWith(OpenIddictConstants.Claims.Prefixes.Private, StringComparison.Ordinal))),
                };

            case OidcConstants.GrantTypes.Password:
                var password = new ResourceOwnerPasswordValidationContext
                {
                    UserName = request.Raw[OidcConstants.TokenRequest.UserName]!,
                    Password = request.Raw[OidcConstants.TokenRequest.Password] ?? string.Empty,
                    Request = request,
                };
                await passwordValidator.ValidateAsync(password, ct);
                if (password.Result.IsError)
                {
                    password.Result.ErrorDescription ??= InvalidPasswordDescription;
                }
                return RequireSubject(password.Result);

            default:
                return RequireSubject(await ValidateExtensionGrantAsync(request, ct));
        }
    }

    private async Task<GrantValidationResult> ValidateExtensionGrantAsync(ValidatedTokenRequest request,
        CancellationToken ct)
    {
        var context = new ExtensionGrantValidationContext { Request = request };
        try
        {
            await extensionGrantValidators.Single(v => v.GrantType == request.GrantType).ValidateAsync(context, ct);
            return context.Result;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Apps expect a refused grant here, never a server error.
            logger.LogError(e, "The validator of grant type {GrantType} failed.", request.GrantType);
            return new GrantValidationResult(TokenRequestErrors.InvalidGrant);
        }
    }

    /// <summary>
    /// Refuses a user grant that a validator accepted without saying for whom.
    /// </summary>
    private static GrantValidationResult RequireSubject(GrantValidationResult result) =>
        !result.IsError && string.IsNullOrEmpty(result.Subject?.FindFirst(JwtClaimTypes.Subject)?.Value)
            ? new GrantValidationResult(TokenRequestErrors.InvalidGrant)
            : result;

    private async Task<bool> IsActiveAsync(ValidatedTokenRequest request, CancellationToken ct)
    {
        var context = new IsActiveContext { Subject = request.Subject!, Client = request.Client };
        await profileService.IsActiveAsync(context, ct);
        return context.IsActive;
    }

    private static void Reject(HandleTokenRequestContext context, TokenRequestState state, ValidationResult result,
        IReadOnlyDictionary<string, object>? customResponse)
    {
        state.ErrorDescription = result.ErrorDescription;
        state.CustomResponse = customResponse;
        context.Reject(string.IsNullOrEmpty(result.Error) ? OidcConstants.TokenErrors.InvalidGrant : result.Error);
    }

    private static ClaimsPrincipal CreatePrincipal(ValidatedTokenRequest request, string[] scopes) =>
        SubjectPrincipal
            // OpenIddict wants a subject on every sign-in. The access token gets its claims from
            // AccessTokenClaimsFactory, and client credentials get no refresh token, so this one goes nowhere.
            .Create(request.Subject?.Claims ?? [new Claim(JwtClaimTypes.Subject, request.ClientId)])
            .SetScopes(scopes)
            .SetPresenters(request.ClientId)
            .SetAccessTokenLifetime(TimeSpan.FromSeconds(request.Client.AccessTokenLifetime));
}
