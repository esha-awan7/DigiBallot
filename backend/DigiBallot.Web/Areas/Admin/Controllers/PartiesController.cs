using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M4: political party CRUD (F-39).</summary>
public sealed class PartiesController(IPartyService parties) : AdminControllerBase
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await parties.GetAllAsync(cancellationToken));

    [HttpGet]
    public IActionResult Create() => View("Form", new PartyFormViewModel());

    [HttpPost]
    public Task<IActionResult> Create(PartyFormViewModel model, CancellationToken cancellationToken)
    {
        model.PartyId = 0;
        return SaveAsync(model, cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await parties.GetAsync(id, cancellationToken);
        return model is null ? NotFound() : View("Form", model);
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, PartyFormViewModel model, CancellationToken cancellationToken)
    {
        model.PartyId = id;
        return SaveAsync(model, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        Flash(await parties.DeleteAsync(id, cancellationToken));
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(PartyFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var result = await parties.SaveAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            return View("Form", model);
        }

        Flash(result);
        return RedirectToAction(nameof(Index));
    }
}
