using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Admin Settings page: how voters are approved after they verify their email.</summary>
public sealed class SettingsController(IApprovalSettingsService approvals) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var current = await approvals.GetAsync(cancellationToken);
        return View(new ApprovalSettingsViewModel { Mode = current.Mode, DelayMinutes = current.DelayMinutes });
    }

    [HttpPost]
    public async Task<IActionResult> Index(ApprovalSettingsViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await approvals.SaveAsync(new ApprovalSettings(model.Mode, model.DelayMinutes), cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            return View(model);
        }

        Success(result.Message);
        return RedirectToAction(nameof(Index));
    }
}
