using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M8: admin dashboard with KPIs and Chart.js charts (F-56 to F-60).</summary>
public sealed class DashboardController(IDashboardService dashboard) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? electionId, CancellationToken cancellationToken) =>
        View(await dashboard.GetDashboardAsync(electionId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> VoterStatusChart(CancellationToken cancellationToken) =>
        Json(await dashboard.GetVoterStatusChartAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> VotersByProvinceChart(CancellationToken cancellationToken) =>
        Json(await dashboard.GetVotersByProvinceChartAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> ProvinceTurnoutChart(int electionId, CancellationToken cancellationToken) =>
        Json(await dashboard.GetProvinceTurnoutChartAsync(electionId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> PartySeatsChart(int electionId, CancellationToken cancellationToken) =>
        Json(await dashboard.GetPartySeatsChartAsync(electionId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> OtpChart(CancellationToken cancellationToken) =>
        Json(await dashboard.GetOtpChartAsync(cancellationToken));
}
