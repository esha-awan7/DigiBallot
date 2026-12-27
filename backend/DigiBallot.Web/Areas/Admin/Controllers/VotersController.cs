using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M3: voter review (approve / reject), edit and delete (F-43, F-44). Paged (decision D14).</summary>
public sealed class VotersController(IVoterService voters) : AdminControllerBase
{
    public async Task<IActionResult> Index(string? search, ReviewStatus? status, int page = 1, CancellationToken cancellationToken = default) =>
        View(await voters.SearchAsync(search, status, page, cancellationToken));

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await voters.GetDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await voters.GetForEditAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, VoterEditViewModel model, CancellationToken cancellationToken)
    {
        model.VoterId = id;
        if (ModelState.IsValid)
        {
            var result = await voters.UpdateAsync(model, cancellationToken);
            if (result.Succeeded)
            {
                Flash(result);
                return RedirectToAction(nameof(Details), new { id });
            }

            AddFormError(result);
        }

        await voters.FillOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Approve(int id, string? returnTo, CancellationToken cancellationToken)
    {
        Flash(await voters.ApproveAsync(id, cancellationToken));
        return BackTo(id, returnTo);
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id, string? returnTo, CancellationToken cancellationToken)
    {
        Flash(await voters.RejectAsync(id, cancellationToken));
        return BackTo(id, returnTo);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await voters.DeleteAsync(id, cancellationToken);
        Flash(result);
        return result.Succeeded ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>After approve / reject from the list, go back to the list (pending queue); otherwise to the details.</summary>
    private IActionResult BackTo(int id, string? returnTo) =>
        returnTo == "list"
            ? RedirectToAction(nameof(Index), new { status = ReviewStatus.Pending })
            : RedirectToAction(nameof(Details), new { id });
}
