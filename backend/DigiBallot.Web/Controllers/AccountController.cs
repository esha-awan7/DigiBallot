using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Controllers;

/// <summary>Module M1: register, verify the email OTP, log in and out (F-23 to F-31).</summary>
public sealed class AccountController(
    IAccountService accounts,
    IOtpService otp,
    IVoterService voters,
    ILocationService locations,
    ICurrentUser currentUser) : AppControllerBase
{
    /* ------------------------------------------------------------------ Register */

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Register(CancellationToken cancellationToken)
    {
        if (currentUser.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new RegisterViewModel { Provinces = await locations.GetProvinceLookupAsync(cancellationToken) });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.Provinces = await locations.GetProvinceLookupAsync(cancellationToken);
            return View(model);
        }

        var result = await accounts.RegisterVoterAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            model.Provinces = await locations.GetProvinceLookupAsync(cancellationToken);
            return View(model);
        }

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Value!);
        Info(string.IsNullOrWhiteSpace(result.Message) ? "Your account was created. Please verify your email." : result.Message);
        return RedirectToAction(nameof(VerifyOtp));
    }

    /// <summary>Dependent drop-down: cities of a province (used by wwwroot/js/register.js).</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Cities(int provinceId, CancellationToken cancellationToken) =>
        Json(await locations.GetCityLookupAsync(provinceId, cancellationToken));

    /// <summary>Dependent drop-down: NA or PA constituencies of a city (used by wwwroot/js/register.js).</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Constituencies(int cityId, ConstituencyType type, CancellationToken cancellationToken)
    {
        if (type == ConstituencyType.Local)
        {
            return Json(Array.Empty<object>());
        }

        return Json(await locations.GetConstituencyLookupAsync(type, cityId, cancellationToken));
    }

    /* ------------------------------------------------------------------ Email OTP */

    [Authorize(Roles = AppRoles.Voter)]
    [HttpGet]
    public async Task<IActionResult> VerifyOtp(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        if (await accounts.IsEmailVerifiedAsync(userId, cancellationToken))
        {
            Success("Your email is already verified.");
            return RedirectToAction("Index", "Profile", new { area = "Voter" });
        }

        return View(new VerifyOtpViewModel { Email = await accounts.GetEmailAsync(userId, cancellationToken) ?? string.Empty });
    }

    [Authorize(Roles = AppRoles.Voter)]
    [HttpPost]
    public async Task<IActionResult> VerifyOtp(VerifyOtpViewModel model, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        model.Email = await accounts.GetEmailAsync(userId, cancellationToken) ?? string.Empty;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await otp.VerifyAsync(userId, model.Code, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            model.Code = string.Empty;
            return View(model);
        }

        /* Instant mode approves now; Delayed and Manual tell the voter what happens next. */
        var next = await voters.ApplyApprovalPolicyAfterVerificationAsync(userId, cancellationToken);
        Success(string.IsNullOrWhiteSpace(next.Message) ? result.Message : next.Message);
        return RedirectToAction("Index", "Profile", new { area = "Voter" });
    }

    [Authorize(Roles = AppRoles.Voter)]
    [HttpPost]
    public async Task<IActionResult> ResendOtp(CancellationToken cancellationToken)
    {
        var result = await accounts.ResendOtpAsync(currentUser.UserId!.Value, cancellationToken);
        Flash(result);
        return RedirectToAction(nameof(VerifyOtp));
    }

    /* ------------------------------------------------------------------ Login / logout */

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (currentUser.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await accounts.LoginAsync(model.Email, model.Password, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            model.Password = string.Empty;
            return View(model);
        }

        var principal = result.Value!;
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        if (principal.IsInRole(AppRoles.Voter))
        {
            var userId = int.Parse(principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
            if (!await accounts.IsEmailVerifiedAsync(userId, cancellationToken))
            {
                Info("Please verify your email address to continue. Use 'Send a new code' if your code has expired.");
                return RedirectToAction(nameof(VerifyOtp));
            }
        }

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        return principal.IsInRole(AppRoles.Admin)
            ? RedirectToAction("Index", "Dashboard", new { area = "Admin" })
            : RedirectToAction("Index", "Profile", new { area = "Voter" });
    }

    /* ------------------------------------------------------------------ Forgot password */

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword()
    {
        if (currentUser.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new ForgotPasswordViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await accounts.RequestPasswordResetAsync(model.Email, cancellationToken);
        Info(result.Message);
        return RedirectToAction(nameof(ResetPassword), new { email = model.Email.Trim() });
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ResetPassword(string? email = null)
    {
        if (currentUser.IsAuthenticated)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new ResetPasswordViewModel { Email = email ?? string.Empty });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.NewPassword = string.Empty;
            model.ConfirmPassword = string.Empty;
            return View(model);
        }

        var result = await accounts.ResetPasswordAsync(model.Email, model.Code, model.NewPassword, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            model.Code = string.Empty;
            model.NewPassword = string.Empty;
            model.ConfirmPassword = string.Empty;
            return View(model);
        }

        Success(result.Message);
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Success("You have been logged out.");
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied() => View();
}
