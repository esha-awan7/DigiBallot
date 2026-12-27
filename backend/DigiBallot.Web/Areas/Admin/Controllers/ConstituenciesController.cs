using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M2: constituency (halqa) CRUD for NA and PA (F-38).</summary>
public sealed class ConstituenciesController(ILocationService locations) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? provinceId, ConstituencyType? type, CancellationToken cancellationToken) =>
        View(new ConstituencyIndexViewModel
        {
            ProvinceId = provinceId,
            Type = type,
            Provinces = await locations.GetProvinceLookupAsync(cancellationToken),
            Constituencies = await locations.GetConstituenciesAsync(provinceId, type, cancellationToken)
        });

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken) =>
        View("Form", new ConstituencyFormViewModel
        {
            Type = ConstituencyType.NA,
            Cities = await locations.GetCityLookupAsync(null, cancellationToken)
        });

    [HttpPost]
    public Task<IActionResult> Create(ConstituencyFormViewModel model, CancellationToken cancellationToken)
    {
        model.ConstituencyId = 0;
        if (model.Type == ConstituencyType.Local)
        {
            ModelState.AddModelError(nameof(model.Type), "Local-government constituencies are part of the design only and cannot be created.");
        }

        return SaveAsync(model, cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await locations.GetConstituencyAsync(id, cancellationToken);
        return model is null ? NotFound() : View("Form", model);
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, ConstituencyFormViewModel model, CancellationToken cancellationToken)
    {
        model.ConstituencyId = id;
        return SaveAsync(model, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        Flash(await locations.DeleteConstituencyAsync(id, cancellationToken));
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(ConstituencyFormViewModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await locations.SaveConstituencyAsync(model, cancellationToken);
            if (result.Succeeded)
            {
                Flash(result);
                return RedirectToAction(nameof(Index));
            }

            AddFormError(result);
        }

        model.Cities = await locations.GetCityLookupAsync(null, cancellationToken);
        return View("Form", model);
    }
}
