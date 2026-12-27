using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M2: city CRUD (F-37).</summary>
public sealed class CitiesController(ILocationService locations) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? provinceId, CancellationToken cancellationToken) =>
        View(new CityIndexViewModel
        {
            ProvinceId = provinceId,
            Provinces = await locations.GetProvinceLookupAsync(cancellationToken),
            Cities = await locations.GetCitiesAsync(provinceId, cancellationToken)
        });

    [HttpGet]
    public async Task<IActionResult> Create(int? provinceId, CancellationToken cancellationToken) =>
        View("Form", new CityFormViewModel
        {
            ProvinceId = provinceId,
            Provinces = await locations.GetProvinceLookupAsync(cancellationToken)
        });

    [HttpPost]
    public Task<IActionResult> Create(CityFormViewModel model, CancellationToken cancellationToken)
    {
        model.CityId = 0;
        return SaveAsync(model, cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await locations.GetCityAsync(id, cancellationToken);
        return model is null ? NotFound() : View("Form", model);
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, CityFormViewModel model, CancellationToken cancellationToken)
    {
        model.CityId = id;
        return SaveAsync(model, cancellationToken);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        Flash(await locations.DeleteCityAsync(id, cancellationToken));
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(CityFormViewModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await locations.SaveCityAsync(model, cancellationToken);
            if (result.Succeeded)
            {
                Flash(result);
                return RedirectToAction(nameof(Index), new { provinceId = model.ProvinceId });
            }

            AddFormError(result);
        }

        model.Provinces = await locations.GetProvinceLookupAsync(cancellationToken);
        return View("Form", model);
    }
}
