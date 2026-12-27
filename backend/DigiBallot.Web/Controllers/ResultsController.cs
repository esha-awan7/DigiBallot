using DigiBallot.Web.Models;
using DigiBallot.Web.Services;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Controllers;

/// <summary>
/// Module M7: results of Closed elections for Admins and Voters (decision D11), plus JSON for the Chart.js charts.
/// </summary>
[Authorize(Roles = AppRoles.AdminOrVoter)]
public sealed class ResultsController(IResultsService results) : AppControllerBase
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await results.GetClosedElectionsAsync(cancellationToken));

    /// <summary>Votes, percentages, winner and margin per constituency (F-52, F-56).</summary>
    public async Task<IActionResult> Constituency(int id, int? constituencyId, CancellationToken cancellationToken)
    {
        var page = await results.GetConstituencyPageAsync(id, constituencyId, cancellationToken);
        if (!page.Succeeded)
        {
            Error(page.Message);
            return RedirectToAction(nameof(Index));
        }

        return View(page.Value);
    }

    /// <summary>Seats won per party (F-53).</summary>
    public async Task<IActionResult> PartySeats(int id, CancellationToken cancellationToken)
    {
        var page = await results.GetPartySeatsPageAsync(id, cancellationToken);
        if (!page.Succeeded)
        {
            Error(page.Message);
            return RedirectToAction(nameof(Index));
        }

        return View(page.Value);
    }

    /// <summary>Turnout overall and by province, city or constituency (F-54).</summary>
    public async Task<IActionResult> Turnout(int id, string? groupBy, CancellationToken cancellationToken)
    {
        var page = await results.GetTurnoutPageAsync(id, groupBy ?? "Province", cancellationToken);
        if (!page.Succeeded)
        {
            Error(page.Message);
            return RedirectToAction(nameof(Index));
        }

        return View(page.Value);
    }

    /* ------------------------------------------------------------------ JSON for charts (F-59) */

    [HttpGet]
    public async Task<IActionResult> ConstituencyChart(int id, int constituencyId, CancellationToken cancellationToken)
    {
        var rows = await results.GetConstituencyResultsAsync(id, constituencyId, cancellationToken);
        if (!rows.Succeeded)
        {
            return BadRequest(new { error = rows.Message });
        }

        var ordered = rows.Value!.OrderBy(r => r.VoteRank).ThenBy(r => r.CandidateName).ToList();
        return Json(new ChartData(
            ordered.Select(r => $"{r.CandidateName} ({r.PartyName})").ToList(),
            [new ChartDataset("Votes", ordered.Select(r => (decimal)r.Votes).ToList())]));
    }

    [HttpGet]
    public async Task<IActionResult> PartySeatsChart(int id, CancellationToken cancellationToken)
    {
        var rows = await results.GetPartySeatsAsync(id, cancellationToken);
        if (!rows.Succeeded)
        {
            return BadRequest(new { error = rows.Message });
        }

        return Json(new ChartData(
            rows.Value!.Select(r => r.PartyName).ToList(),
            [new ChartDataset("Seats", rows.Value!.Select(r => (decimal)r.Seats).ToList())]));
    }

    [HttpGet]
    public async Task<IActionResult> TurnoutChart(int id, string? groupBy, CancellationToken cancellationToken)
    {
        var rows = await results.GetTurnoutAsync(id, ResultsService.NormalizeGroupBy(groupBy), cancellationToken);
        if (!rows.Succeeded)
        {
            return BadRequest(new { error = rows.Message });
        }

        return Json(new ChartData(
            rows.Value!.Select(r => r.GroupName).ToList(),
            [new ChartDataset("Turnout %", rows.Value!.Select(r => r.TurnoutPercent).ToList())]));
    }
}
