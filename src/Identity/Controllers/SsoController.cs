using System.Security.Claims;
using Bit.Core.Auth.IdentityServer;
using Bit.Core.Auth.MicrosoftSso;
using Bit.Core.Auth.Models.Business.Tokenables;
using Bit.Core.Models.Api;
using Bit.Core.Settings;
using Bit.Core.Tokens;
using Bit.Identity.IdentityServer.SignIn;
using Bit.Identity.MicrosoftSso;
using Bit.Identity.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Identity.Controllers;

/// <summary>
/// Sign in with Microsoft. The apps open the authorize endpoint, which sends people here. When Microsoft has confirmed who
/// they are, they go back to the authorize endpoint, which gives the app its code.
/// </summary>
[Route("sso/[action]")]
public class SsoController(
    IAuthorizationRequestValidator authorizationRequestValidator,
    IMicrosoftSsoOrganizationQuery microsoftSsoOrganizationQuery,
    IMicrosoftSignInCommand microsoftSignInCommand,
    IDataProtectorTokenFactory<SsoTokenable> ssoTokenFactory,
    IGlobalSettings globalSettings,
    ILogger<SsoController> logger) : Controller
{
    private const string ReturnUrlItem = "return_url";
    private const string OrganizationIdItem = "organizationId";
    private static readonly TimeSpan _loginCookieLifetime = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Tells an app if people can sign in with Microsoft for an organization, and gives it a token to start with.
    /// </summary>
    /// <param name="domainHint">The identifier of the organization.</param>
    [HttpGet]
    public async Task<IActionResult> PreValidate(string? domainHint)
    {
        if (string.IsNullOrWhiteSpace(domainHint))
        {
            return BadRequest(new ErrorResponseModel("Enter the identifier of your organization."));
        }

        var organization = await microsoftSsoOrganizationQuery.GetByIdentifierAsync(domainHint);
        if (organization is null)
        {
            return BadRequest(new ErrorResponseModel(MessageFor(MicrosoftSignInError.NotAvailable)));
        }

        var token = new SsoTokenable(organization.Organization, globalSettings.Sso.SsoTokenLifetimeInSeconds);
        return Json(new { token = ssoTokenFactory.Protect(token) });
    }

    /// <summary>
    /// Sends the person to Microsoft.
    /// </summary>
    /// <param name="returnUrl">The authorize request that the person came from.</param>
    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl)
    {
        var request = await ReadReturnUrlAsync(returnUrl);
        var identifier = request?.Parameters["domain_hint"];
        var organization = string.IsNullOrWhiteSpace(identifier)
            ? null
            : await microsoftSsoOrganizationQuery.GetByIdentifierAsync(identifier);
        if (organization is null ||
            request?.Parameters[SsoTokenable.TokenIdentifier] is not { } protectedToken ||
            !ssoTokenFactory.TryUnprotect(protectedToken, out var token) ||
            !token.TokenIsValid(organization.Organization))
        {
            return Refuse(MicrosoftSignInError.NotAvailable);
        }

        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(ExternalCallback)),
            Items =
            {
                [ReturnUrlItem] = returnUrl,
                [OrganizationIdItem] = organization.Organization.Id.ToString(),
            },
        };
        return Challenge(properties, AuthenticationSchemes.IdentitySsoOidc);
    }

    /// <summary>
    /// Runs after Microsoft's answer was checked. Signs the person in if the rules allow it.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ExternalCallback()
    {
        var external = await HttpContext.AuthenticateAsync(AuthenticationSchemes.IdentityExternalCookie);
        if (!external.Succeeded)
        {
            return Refuse(MicrosoftSignInError.MicrosoftFailed);
        }
        // It is only good for one attempt
        await HttpContext.SignOutAsync(AuthenticationSchemes.IdentityExternalCookie);

        var returnUrl = external.Properties.Items.TryGetValue(ReturnUrlItem, out var item) ? item : null;
        var request = await ReadReturnUrlAsync(returnUrl);
        if (request is null ||
            !external.Properties.Items.TryGetValue(OrganizationIdItem, out var organizationIdItem) ||
            !Guid.TryParse(organizationIdItem, out var organizationId) ||
            MicrosoftOpenIdConnect.ReadIdentity(external.Principal) is not { } identity)
        {
            return Refuse(MicrosoftSignInError.MicrosoftFailed);
        }

        var result = await microsoftSignInCommand.SignInAsync(identity, organizationId);
        if (result.User is not { } user)
        {
            var error = result.Error ?? MicrosoftSignInError.NotAvailable;
            logger.LogInformation("Refused a Microsoft account for organization {OrganizationId}: {Error}.",
                organizationId, error);
            return Refuse(error);
        }

        await HttpContext.SignInAsync(AuthenticationSchemes.IdentityLoginCookie,
            LoginPrincipal.Create(user.Id.ToString(), user.Email, AuthenticationSchemes.IdentitySsoOidc,
                [new Claim(OrganizationIdItem, organizationId.ToString())]),
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(_loginCookieLifetime),
            });

        // ReadReturnUrlAsync accepted this address, so it stays on this server
        return IsNativeClient(request)
            ? View("Redirect", new RedirectViewModel { RedirectUrl = returnUrl })
            : Redirect(returnUrl!);
    }

    /// <summary>
    /// Explains why Microsoft did not sign the person in.
    /// </summary>
    [HttpGet]
    public IActionResult Failed(MicrosoftSignInError reason) =>
        Refuse(Enum.IsDefined(reason) ? reason : MicrosoftSignInError.MicrosoftFailed);

    /// <summary>
    /// Where Microsoft sends an administrator who approved JAM Vault for their business. This proves nothing: anyone can
    /// open it.
    /// </summary>
    [HttpGet]
    public IActionResult Approved(string? error) => View("SsoMessage", string.IsNullOrEmpty(error)
        ? new SsoMessageViewModel("Thank you", "Microsoft has finished the approval step for JAM Vault.")
        : new SsoMessageViewModel("JAM Vault was not approved",
            "Try again with an account that is an administrator in Microsoft Entra."));

    private async Task<AuthorizationRequest?> ReadReturnUrlAsync(string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl)
            ? null
            : await authorizationRequestValidator.ReadReturnUrlAsync(returnUrl, Request.PathBase,
                HttpContext.RequestAborted);

    private ViewResult Refuse(MicrosoftSignInError error)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("SsoMessage", new SsoMessageViewModel("We could not sign you in", MessageFor(error)));
    }

    private static string MessageFor(MicrosoftSignInError error) => error switch
    {
        MicrosoftSignInError.NotAvailable =>
            "Sign in with Microsoft is not available for this organization, or the page was open for too long. " +
            "Try again, or log in with your master password.",
        MicrosoftSignInError.WrongMicrosoftAccount =>
            "That Microsoft account does not belong to your organization. Try again and choose your work account.",
        MicrosoftSignInError.NoAccount =>
            "There is no JAM Vault account for that Microsoft account yet. Ask your administrator for an invitation, and " +
            "create your account from the email.",
        MicrosoftSignInError.EmailNotOnVerifiedDomain =>
            "Your JAM Vault email address is not on a domain that your organization has verified. Ask your administrator.",
        MicrosoftSignInError.NotAMember =>
            "You are not an active member of this organization in JAM Vault. Accept your invitation first, or ask your " +
            "administrator.",
        MicrosoftSignInError.LinkedToAnotherMicrosoftAccount =>
            "Your JAM Vault account is linked to a different Microsoft account. Ask your administrator to remove you from " +
            "the organization and invite you again.",
        _ => "Microsoft did not complete the sign-in. Try again.",
    };

    private static bool IsNativeClient(AuthorizationRequest request) =>
        !request.RedirectUri.StartsWith("http", StringComparison.Ordinal);
}
