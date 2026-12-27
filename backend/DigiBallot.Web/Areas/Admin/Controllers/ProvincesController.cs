using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M2: province CRUD (F-36).</summary>
public sealed class ProvincesController(ILocationService locations) : AdminControllerBase
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await locations.GetProvincesAsync(cancellationToken));

    [HttpGet]
    public IActionResult Create() => View("Form", new ProvinceFormViewModel());

    [HttpPost]
    public Task<IActionResult> Create(ProvinceFormViewModel model, CancellationToken cancellationToken)
    {
        model.ProvinceId = 0;
        return SaveAsync(model, cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await locations.GetProvinceAsync(id, cancellationToken);
        return model is null ? NotFound() : View("Form", model);
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, ProvinceFormViewModel model, CancellationToken cancellationToken)
    {
        model.ProvinceId = id;
        return SaveAsync(model, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        Flash(await locations.DeleteProvinceAsync(id, cancellationToken));
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(ProvinceFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var result = await locations.SaveProvinceAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            AddFormError(result);
            return View("Form", model);
        }

        Flash(result);
        return RedirectToAction(nameof(Index));
    }
}
