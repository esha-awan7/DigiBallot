using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M5: schedule, open and close elections, and manage eligibility (F-40, F-45).</summary>
public sealed class ElectionsController(IElectionService elections) : AdminControllerBase
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await elections.GetAllAsync(cancellationToken));

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await elections.GetDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        var start = DateTime.Today.AddDays(7).AddHours(8);
        return View("Form", new ElectionFormViewModel { StartDate = start, EndDate = start.AddHours(9) });
    }

    [HttpPost]
    public async Task<IActionResult> Create(ElectionFormViewModel model, CancellationToken cancellationToken)
    {
        model.ElectionId = 0;
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var result = await elections.CreateAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            return View("Form", model);
        }

        Flash(result);
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await elections.GetForEditAsync(id, cancellationToken);
        return model is null ? NotFound() : View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, ElectionFormViewModel model, CancellationToken cancellationToken)
    {
        model.ElectionId = id;
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var result = await elections.UpdateAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            return View("Form", model);
        }

        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await elections.DeleteAsync(id, cancellationToken);
        Flash(result);
        return result.Succeeded ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Open(int id, CancellationToken cancellationToken)
    {
        Flash(await elections.OpenAsync(id, cancellationToken));
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Close(int id, CancellationToken cancellationToken)
    {
        Flash(await elections.CloseAsync(id, cancellationToken));
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Eligibility(int id, string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        var model = await elections.GetEligibilityAsync(id, search, page, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> AssignAll(int id, CancellationToken cancellationToken)
    {
        Flash(await elections.AssignAllApprovedAsync(id, cancellationToken));
        return RedirectToAction(nameof(Eligibility), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> AddEligibility(int id, string? sampleCnic, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sampleCnic))
        {
            Error("Please enter the voter's sample CNIC.");
        }
        else
        {
            Flash(await elections.AddEligibilityAsync(id, sampleCnic, cancellationToken));
        }

        return RedirectToAction(nameof(Eligibility), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveEligibility(int id, int voterId, string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        Flash(await elections.RemoveEligibilityAsync(id, voterId, cancellationToken));
        return RedirectToAction(nameof(Eligibility), new { id, search, page });
    }
}
