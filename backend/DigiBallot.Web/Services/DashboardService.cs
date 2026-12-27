using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>
/// Module M8 (part 1): admin dashboard KPIs (F-56 to F-58) and chart data (F-59, F-60).
/// Counts only: who voted is never linked to what was voted.
/// </summary>
public sealed class DashboardService(DigiBallotDbContext db, IResultsService results) : IDashboardService
{
    public async Task<DashboardViewModel> GetDashboardAsync(int? electionId, CancellationToken cancellationToken = default)
    {
        var statusCounts = await db.Voters.AsNoTracking()
            .GroupBy(v => v.ApprovalStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var registered = statusCounts.Sum(s => s.Count);
        var approved = statusCounts.Where(s => s.Status == ReviewStatus.Approved).Sum(s => s.Count);
        var pending = statusCounts.Where(s => s.Status == ReviewStatus.Pending).Sum(s => s.Count);

        var otpIssued = await db.EmailOtps.CountAsync(cancellationToken);
        var otpUsed = await db.EmailOtps.CountAsync(o => o.IsUsed, cancellationToken);

        var electionStatus = await db.Elections.AsNoTracking()
            .GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var candidates = await db.Candidates.AsNoTracking()
            .GroupBy(c => c.ScrutinyStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var totalVotes = await db.VoterParticipation.CountAsync(cancellationToken);

        var model = new DashboardViewModel
        {
            PendingVoters = pending,
            PendingCandidates = candidates.Where(c => c.Status == ReviewStatus.Pending).Sum(c => c.Count),
            Kpis =
            [
                new KpiCard("Registered voters", registered.ToString("N0"), $"{pending:N0} waiting for approval", "bi-person-vcard", "primary"),
                new KpiCard("Approved voters", approved.ToString("N0"),
                    registered == 0 ? "No voters yet" : $"{Percent(approved, registered):0.0}% of registered", "bi-person-check", "success"),
                new KpiCard("OTP success rate", otpIssued == 0 ? "-" : $"{Percent(otpUsed, otpIssued):0.0}%",
                    $"{otpUsed:N0} of {otpIssued:N0} codes verified", "bi-shield-lock", "info"),
                new KpiCard("Votes cast", totalVotes.ToString("N0"), "All elections, all time", "bi-check2-square", "warning"),
                new KpiCard("Elections", electionStatus.Sum(e => e.Count).ToString("N0"),
                    $"{Count(electionStatus.Where(e => e.Status == ElectionStatus.Active).Select(e => e.Count))} active, " +
                    $"{Count(electionStatus.Where(e => e.Status == ElectionStatus.Upcoming).Select(e => e.Count))} upcoming, " +
                    $"{Count(electionStatus.Where(e => e.Status == ElectionStatus.Closed).Select(e => e.Count))} closed",
                    "bi-calendar2-check", "secondary"),
                new KpiCard("Candidates", candidates.Sum(c => c.Count).ToString("N0"),
                    $"{Count(candidates.Where(c => c.Status == ReviewStatus.Approved).Select(c => c.Count))} approved, " +
                    $"{Count(candidates.Where(c => c.Status == ReviewStatus.Pending).Select(c => c.Count))} pending",
                    "bi-person-badge", "danger")
            ]
        };

        /* Active elections with live progress (counts only). */
        model.ActiveElections = await db.Elections.AsNoTracking()
            .Where(e => e.Status == ElectionStatus.Active)
            .OrderBy(e => e.EndDate)
            .Select(e => new ElectionListItem(
                e.ElectionId, e.Title, e.Type, e.StartDate, e.EndDate, e.Status,
                e.Candidates.Count(),
                e.Candidates.Count(c => c.ScrutinyStatus == ReviewStatus.Approved),
                e.Eligibilities.Count(),
                db.VoterParticipation.Count(p => p.ElectionId == e.ElectionId)))
            .ToListAsync(cancellationToken);

        /* Closed elections for the results charts; default to the most recent one. */
        var closed = await db.Elections.AsNoTracking()
            .Where(e => e.Status == ElectionStatus.Closed)
            .OrderByDescending(e => e.StartDate)
            .Select(e => new LookupItem(e.ElectionId, e.Title, null))
            .ToListAsync(cancellationToken);

        model.ClosedElections = closed;
        var selected = closed.FirstOrDefault(c => c.Id == electionId) ?? closed.FirstOrDefault();
        model.SelectedElectionId = selected?.Id;
        model.SelectedElectionTitle = selected?.Name;

        if (selected is not null)
        {
            var page = await results.GetConstituencyPageAsync(selected.Id, null, cancellationToken);
            var seats = await results.GetPartySeatsAsync(selected.Id, cancellationToken);

            if (page.Succeeded)
            {
                model.ElectionKpis.AddRange(page.Value!.Kpis);
            }

            if (seats.Succeeded && seats.Value!.Count > 0)
            {
                var leader = seats.Value.OrderByDescending(s => s.Seats).First();
                var tiedLeaders = seats.Value.Count(s => s.Seats == leader.Seats);
                model.ElectionKpis.Add(new KpiCard(
                    "Most seats",
                    leader.Seats == 0 ? "-" : tiedLeaders > 1 ? $"{tiedLeaders} parties tied" : leader.PartyName,
                    leader.Seats == 0 ? "No seats decided" : $"{leader.Seats} seat(s)",
                    "bi-flag",
                    "danger"));
            }
        }

        return model;
    }

    public async Task<ChartData> GetVoterStatusChartAsync(CancellationToken cancellationToken = default)
    {
        var counts = await db.Voters.AsNoTracking()
            .GroupBy(v => v.ApprovalStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var order = new[] { ReviewStatus.Approved, ReviewStatus.Pending, ReviewStatus.Rejected };
        return new ChartData(
            order.Select(s => s.ToString()).ToList(),
            [new ChartDataset("Voters", order.Select(s => (decimal)counts.Where(c => c.Status == s).Sum(c => c.Count)).ToList())]);
    }

    public async Task<ChartData> GetVotersByProvinceChartAsync(CancellationToken cancellationToken = default)
    {
        /* A voter's province is the province of their NA constituency (NA and PA are always in the same province). */
        var rows = await db.VoterConstituencies.AsNoTracking()
            .Where(vc => vc.ConstituencyType == ConstituencyType.NA)
            .Select(vc => new
            {
                Province = vc.Constituency.City.Province.ProvinceName,
                IsApproved = vc.Voter.ApprovalStatus == ReviewStatus.Approved
            })
            .GroupBy(x => x.Province)
            .Select(g => new
            {
                Province = g.Key,
                Registered = g.Count(),
                Approved = g.Count(x => x.IsApproved)
            })
            .OrderBy(x => x.Province)
            .ToListAsync(cancellationToken);

        return new ChartData(
            rows.Select(r => r.Province).ToList(),
            [
                new ChartDataset("Registered", rows.Select(r => (decimal)r.Registered).ToList()),
                new ChartDataset("Approved", rows.Select(r => (decimal)r.Approved).ToList())
            ]);
    }

    public async Task<ChartData> GetProvinceTurnoutChartAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var turnout = await results.GetTurnoutAsync(electionId, "Province", cancellationToken);
        var rows = turnout.Succeeded ? turnout.Value! : [];

        return new ChartData(
            rows.Select(r => r.GroupName).ToList(),
            [new ChartDataset("Turnout %", rows.Select(r => r.TurnoutPercent).ToList())]);
    }

    public async Task<ChartData> GetPartySeatsChartAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var seats = await results.GetPartySeatsAsync(electionId, cancellationToken);
        var rows = seats.Succeeded ? seats.Value! : [];

        return new ChartData(
            rows.Select(r => r.PartyName).ToList(),
            [new ChartDataset("Seats", rows.Select(r => (decimal)r.Seats).ToList())]);
    }

    public async Task<ChartData> GetOtpChartAsync(CancellationToken cancellationToken = default)
    {
        var issued = await db.EmailOtps.CountAsync(cancellationToken);
        var used = await db.EmailOtps.CountAsync(o => o.IsUsed, cancellationToken);

        return new ChartData(
            ["Verified", "Expired, cancelled or unused"],
            [new ChartDataset("Codes", [used, issued - used])]);
    }

    private static decimal Percent(int part, int whole) => whole == 0 ? 0 : Math.Round(100m * part / whole, 1);

    private static int Count(IEnumerable<int> values) => values.Sum();
}
