using System.Security.Claims;
using Bit.Admin.Auth.IdentityServer;
using Bit.Admin.Auth.Models;
using Bit.Admin.Auth.TwoStep;
using Bit.Admin.Services;
using Bit.Core.Platform.AdminActivity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Bit.Admin.Auth.Controllers;

/// <summary>
/// The second step of signing in. Every action needs the cookie that the first step leaves.
/// </summary>
[Route("login/two-step")]
[ResponseCache(NoStore = true)]
public class TwoStepController(
    IAdminTwoStepService twoStepService,
    PasswordlessSignInManager<IdentityUser> signInManager,
    UserManager<IdentityUser> userManager,
    IAdminActivityLogger activityLogger) : Controller
{
    private const string _wrongCode = "That code is not right. Codes change every 30 seconds, so try the newest one.";
    private const string _locked = "Too many wrong codes. Wait 15 minutes and try again.";

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var session = await TwoStepSession.ReadAsync(HttpContext);
        if (session is null)
        {
            return StartAgain();
        }

        return session.Recovered || !await twoStepService.IsSetUpAsync(session.Email)
            ? RedirectToAction(nameof(SetUp))
            : View(new TwoStepCodeModel());
    }

    [HttpPost("")]
    public async Task<IActionResult> Index(TwoStepCodeModel model)
    {
        var session = await TwoStepSession.ReadAsync(HttpContext);
        if (session is null)
        {
            return StartAgain();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await twoStepService.VerifyCodeAsync(session.Email, model.Code);
        return result == TwoStepResult.Succeeded
            ? await FinishAsync(session)
            : await RefuseAsync(session, result, _wrongCode);
    }

    [HttpGet("set-up")]
    public async Task<IActionResult> SetUp()
    {
        var session = await TwoStepSession.ReadAsync(HttpContext);
        if (session is null)
        {
            return StartAgain();
        }

        if (!session.Recovered && await twoStepService.IsSetUpAsync(session.Email))
        {
            return RedirectToAction(nameof(Index));
        }

        var setUp = twoStepService.StartSetUp(session.Email);
        return View(new TwoStepSetUpModel { SetUp = setUp, Ticket = setUp.Ticket });
    }

    [HttpPost("set-up")]
    public async Task<IActionResult> SetUp(TwoStepSetUpModel model)
    {
        var session = await TwoStepSession.ReadAsync(HttpContext);
        if (session is null)
        {
            return StartAgain();
        }

        var setUp = twoStepService.ReadSetUp(session.Email, model.Ticket ?? string.Empty);
        if (setUp is null)
        {
            return RedirectToAction(nameof(SetUp));
        }

        model.SetUp = setUp;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var recoveryCode = await twoStepService.FinishSetUpAsync(
            session.Email, model.Ticket!, model.Code, session.Recovered);
        if (recoveryCode is null)
        {
            ModelState.AddModelError(nameof(model.Code), _wrongCode);
            return View(model);
        }

        await activityLogger.LogSignInAsync(AdminActivityType.TwoStepSetUp, session.Email);
        if (!await SignInAsync(session))
        {
            return StartAgain();
        }

        return View("RecoveryCode", new RecoveryCodeModel(recoveryCode, GetReturnUrl(session)));
    }

    [HttpGet("recover")]
    public async Task<IActionResult> Recover() =>
        await TwoStepSession.ReadAsync(HttpContext) is null ? StartAgain() : View(new TwoStepCodeModel());

    [HttpPost("recover")]
    public async Task<IActionResult> Recover(TwoStepCodeModel model)
    {
        var session = await TwoStepSession.ReadAsync(HttpContext);
        if (session is null)
        {
            return StartAgain();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await twoStepService.VerifyRecoveryCodeAsync(session.Email, model.Code);
        if (result != TwoStepResult.Succeeded)
        {
            return await RefuseAsync(session, result, "That recovery code is not right.");
        }

        await activityLogger.LogSignInAsync(AdminActivityType.RecoveryCodeUsed, session.Email);
        await (session with { Recovered = true }).SaveAsync(HttpContext);
        return RedirectToAction(nameof(SetUp));
    }

    private async Task<IActionResult> RefuseAsync(TwoStepSession session, TwoStepResult result, string message)
    {
        if (result == TwoStepResult.Locked)
        {
            await activityLogger.LogSignInAsync(AdminActivityType.TwoStepLocked, session.Email);
            message = _locked;
        }

        ModelState.Clear();
        ModelState.AddModelError(nameof(TwoStepCodeModel.Code), message);
        return View(new TwoStepCodeModel());
    }

    private async Task<IActionResult> FinishAsync(TwoStepSession session) =>
        await SignInAsync(session) ? Redirect(GetReturnUrl(session)) : StartAgain();

    private async Task<bool> SignInAsync(TwoStepSession session)
    {
        await TwoStepSession.EndAsync(HttpContext);

        // Looked up again, because the list of admins may have changed since the first step.
        var user = await userManager.FindByEmailAsync(session.Email);
        if (user is null)
        {
            return false;
        }

        await signInManager.SignInWithClaimsAsync(user, session.CreateFinalProperties(),
            [new Claim(TwoStepPolicy.ClaimType, TwoStepPolicy.ClaimValue)]);
        await activityLogger.LogSignInAsync(AdminActivityType.SignedIn, session.Email);
        return true;
    }

    private string GetReturnUrl(TwoStepSession session) =>
        !string.IsNullOrWhiteSpace(session.ReturnUrl) && Url.IsLocalUrl(session.ReturnUrl)
            ? session.ReturnUrl
            : Url.Action("Index", "Home")!;

    private RedirectToActionResult StartAgain() => RedirectToAction("Index", "Login", new { error = 6 });
}
