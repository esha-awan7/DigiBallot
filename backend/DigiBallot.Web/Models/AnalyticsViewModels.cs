using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Models.Results;

namespace DigiBallot.Web.Models;

/* ---------------------------------------------------------------- Shared chart and KPI types */

/// <summary>A KPI tile on the dashboard and results pages.</summary>
public sealed record KpiCard(string Title, string Value, string? Subtitle = null, string Icon = "bi-bar-chart", string Accent = "primary");

/// <summary>One series of numbers for Chart.js.</summary>
public sealed record ChartDataset(string Label, IReadOnlyList<decimal> Data);

/// <summary>JSON shape returned by the chart endpoints and read by wwwroot/js/charts.js.</summary>
public sealed record ChartData(IReadOnlyList<string> Labels, IReadOnlyList<ChartDataset> Datasets);

/// <summary>Short description of an election shown at the top of result pages.</summary>
public sealed record ElectionHeader(int ElectionId, string Title, ElectionType Type, DateTime StartDate, DateTime EndDate, ElectionStatus Status);

/* ---------------------------------------------------------------- Admin dashboard */

public sealed class DashboardViewModel
{
    public List<KpiCard> Kpis { get; set; } = [];
    public List<KpiCard> ElectionKpis { get; set; } = [];
    public List<LookupItem> ClosedElections { get; set; } = [];
    public int? SelectedElectionId { get; set; }
    public string? SelectedElectionTitle { get; set; }
    public int PendingVoters { get; set; }
    public int PendingCandidates { get; set; }
    public List<ElectionListItem> ActiveElections { get; set; } = [];
}

/* ---------------------------------------------------------------- Results */

public sealed record ElectionResultCard(int ElectionId, string Title, ElectionType Type, DateTime StartDate, int ConstituencyCount, int VotesCast, int EligibleVoters)
{
    public decimal TurnoutPercent => EligibleVoters == 0 ? 0 : Math.Round(100m * VotesCast / EligibleVoters, 2);
}

public sealed class ResultsIndexViewModel
{
    public List<ElectionResultCard> Elections { get; set; } = [];
}

/// <summary>All candidate rows of one constituency plus its outcome.</summary>
public sealed class ConstituencyResultGroup
{
    public int ConstituencyId { get; set; }
    public string ConstituencyCode { get; set; } = string.Empty;
    public string CityName { get; set; } = string.Empty;
    public string ProvinceName { get; set; } = string.Empty;
    public int TotalVotes { get; set; }
    public bool IsTie { get; set; }
    public ConstituencyResultRow? Winner { get; set; }
    public List<ConstituencyResultRow> Rows { get; set; } = [];

    public string Outcome => Winner is not null ? "Winner declared" : IsTie ? "Tie - no winner" : "No votes - no winner";
}

public sealed class ConstituencyResultsViewModel
{
    public ElectionHeader Election { get; set; } = null!;
    public int? SelectedConstituencyId { get; set; }
    public List<LookupItem> Constituencies { get; set; } = [];
    public List<ConstituencyResultGroup> Groups { get; set; } = [];
    public List<KpiCard> Kpis { get; set; } = [];
}

public sealed class PartySeatsViewModel
{
    public ElectionHeader Election { get; set; } = null!;
    public List<PartySeatRow> Rows { get; set; } = [];
    public int SeatsDecided => Rows.Sum(r => r.Seats);
    public int TotalSeats { get; set; }
}

public sealed class TurnoutViewModel
{
    public ElectionHeader Election { get; set; } = null!;
    public string GroupBy { get; set; } = "Province";
    public TurnoutRow? Overall { get; set; }
    public List<TurnoutRow> Rows { get; set; } = [];
}

/* ---------------------------------------------------------------- Audit log */

public sealed record AuditLogItem(
    int LogId,
    string TableName,
    AuditAction Action,
    string? ChangedByName,
    string? ChangedByEmail,
    DateTime ChangedAt,
    string Details);

public sealed class AuditLogIndexViewModel
{
    public string? TableName { get; set; }
    public AuditAction? Action { get; set; }
    public PagedList<AuditLogItem> Logs { get; set; } = new([], 1, PagedList<AuditLogItem>.DefaultPageSize, 0);
}

/* ---------------------------------------------------------------- Errors */

public sealed class ErrorViewModel
{
    public string? RequestId { get; set; }
    public int StatusCode { get; set; }
    public string Title { get; set; } = "Something went wrong";
    public string Message { get; set; } = "An unexpected error occurred. Please try again.";
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
