using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M4: candidate CRUD and scrutiny (F-41, F-42).</summary>
public sealed class CandidatesController(ICandidateService candidates) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? electionId, ReviewStatus? status, CancellationToken cancellationToken) =>
        View(await candidates.GetIndexAsync(electionId, status, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Create(int electionId, CancellationToken cancellationToken)
    {
        var form = await candidates.GetNewFormAsync(electionId, cancellationToken);
        if (!form.Succeeded)
        {
            Error(form.Message);
            return RedirectToAction(nameof(Index), new { electionId });
        }

        return View("Form", form.Value);
    }

    [HttpPost]
    public Task<IActionResult> Create(CandidateFormViewModel model, CancellationToken cancellationToken)
    {
        model.CandidateId = 0;
        return SaveAsync(model, cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await candidates.GetForEditAsync(id, cancellationToken);
        return model is null ? NotFound() : View("Form", model);
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, CandidateFormViewModel model, CancellationToken cancellationToken)
    {
        model.CandidateId = id;
        return SaveAsync(model, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var electionId = await candidates.GetElectionIdAsync(id, cancellationToken);
        Flash(await candidates.DeleteAsync(id, cancellationToken));
        return RedirectToAction(nameof(Index), new { electionId });
    }

    [HttpPost]
    public async Task<IActionResult> Approve(int id, ReviewStatus? status, CancellationToken cancellationToken)
    {
        var electionId = await candidates.GetElectionIdAsync(id, cancellationToken);
        Flash(await candidates.ApproveAsync(id, cancellationToken));
        return RedirectToAction(nameof(Index), new { electionId, status });
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id, ReviewStatus? status, CancellationToken cancellationToken)
    {
        var electionId = await candidates.GetElectionIdAsync(id, cancellationToken);
        Flash(await candidates.RejectAsync(id, cancellationToken));
        return RedirectToAction(nameof(Index), new { electionId, status });
    }

    private async Task<IActionResult> SaveAsync(CandidateFormViewModel model, CancellationToken cancellationToken)
    {
        if (model.IsEdit)
        {
            /* The election of an existing candidate never changes; read it from the database, not the form. */
            model.ElectionId = await candidates.GetElectionIdAsync(model.CandidateId, cancellationToken) ?? 0;
        }

        if (ModelState.IsValid)
        {
            var result = await candidates.SaveAsync(model, cancellationToken);
            if (result.Succeeded)
            {
                Flash(result);
                return RedirectToAction(nameof(Index), new { electionId = model.ElectionId });
            }

            AddFormError(result);
        }

        await candidates.FillOptionsAsync(model, cancellationToken);
        return View("Form", model);
    }
}
