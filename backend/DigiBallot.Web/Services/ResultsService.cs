using System.Data;
using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Models.Results;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>
/// Module M7: results (F-52 to F-56). Everything is read through the three result procedures,
/// which refuse (error 50020) until the election is Closed. The app login cannot read Ballots directly.
/// </summary>
public sealed class ResultsService(DigiBallotDbContext db) : IResultsService
{
    public static readonly IReadOnlyList<string> GroupByOptions = ["Overall", "Province", "City", "Constituency"];

    private const string NotClosedMessage = "Results are available only after the election is closed.";

    public async Task<ResultsIndexViewModel> GetClosedElectionsAsync(CancellationToken cancellationToken = default)
    {
        var cards = await db.Elections.AsNoTracking()
            .Where(e => e.Status == ElectionStatus.Closed)
            .OrderByDescending(e => e.StartDate)
            .Select(e => new ElectionResultCard(
                e.ElectionId,
                e.Title,
                e.Type,
                e.StartDate,
                e.Candidates.Where(c => c.ScrutinyStatus == ReviewStatus.Approved).Select(c => c.ConstituencyId).Distinct().Count(),
                db.VoterParticipation.Count(p => p.ElectionId == e.ElectionId),
                e.Eligibilities.Count()))
            .ToListAsync(cancellationToken);

        return new ResultsIndexViewModel { Elections = cards };
    }

    public Task<ElectionHeader?> GetHeaderAsync(int electionId, CancellationToken cancellationToken = default) =>
        db.Elections.AsNoTracking()
            .Where(e => e.ElectionId == electionId)
            .Select(e => new ElectionHeader(e.ElectionId, e.Title, e.Type, e.StartDate, e.EndDate, e.Status))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<OperationResult<List<ConstituencyResultRow>>> GetConstituencyResultsAsync(int electionId, int? constituencyId = null, CancellationToken cancellationToken = default) =>
        RunAsync<ConstituencyResultRow>(
            "EXEC dbo.sp_GetConstituencyResults @ElectionId = @ElectionId, @ConstituencyId = @ConstituencyId",
            [IntParameter("@ElectionId", electionId), IntParameter("@ConstituencyId", constituencyId)],
            cancellationToken);

    public Task<OperationResult<List<PartySeatRow>>> GetPartySeatsAsync(int electionId, CancellationToken cancellationToken = default) =>
        RunAsync<PartySeatRow>(
            "EXEC dbo.sp_GetPartySeats @ElectionId = @ElectionId",
            [IntParameter("@ElectionId", electionId)],
            cancellationToken);

    public Task<OperationResult<List<TurnoutRow>>> GetTurnoutAsync(int electionId, string groupBy, CancellationToken cancellationToken = default)
    {
        var group = NormalizeGroupBy(groupBy);
        return RunAsync<TurnoutRow>(
            "EXEC dbo.sp_GetTurnout @ElectionId = @ElectionId, @GroupBy = @GroupBy",
            [IntParameter("@ElectionId", electionId), new SqlParameter("@GroupBy", SqlDbType.NVarChar, 20) { Value = group }],
            cancellationToken);
    }

    public async Task<OperationResult<ConstituencyResultsViewModel>> GetConstituencyPageAsync(int electionId, int? constituencyId, CancellationToken cancellationToken = default)
    {
        var header = await GetHeaderAsync(electionId, cancellationToken);
        if (header is null)
        {
            return OperationResult<ConstituencyResultsViewModel>.Fail("The election was not found.");
        }

        var results = await GetConstituencyResultsAsync(electionId, null, cancellationToken);
        if (!results.Succeeded)
        {
            return OperationResult<ConstituencyResultsViewModel>.Fail(results.Message);
        }

        var groups = BuildGroups(results.Value!);
        var turnout = await GetTurnoutAsync(electionId, "Overall", cancellationToken);
        var overall = turnout.Succeeded ? turnout.Value!.FirstOrDefault() : null;

        var model = new ConstituencyResultsViewModel
        {
            Election = header,
            SelectedConstituencyId = constituencyId,
            Constituencies = groups.Select(g => new LookupItem(g.ConstituencyId, $"{g.ConstituencyCode} ({g.CityName})", g.ProvinceName)).ToList(),
            Groups = constituencyId.HasValue ? groups.Where(g => g.ConstituencyId == constituencyId.Value).ToList() : groups,
            Kpis =
            [
                new KpiCard("Total votes", groups.Sum(g => g.TotalVotes).ToString("N0"), "Ballots counted", "bi-check2-square", "primary"),
                new KpiCard("Turnout", overall is null ? "-" : $"{overall.TurnoutPercent:0.00}%",
                    overall is null ? null : $"{overall.VotesCast:N0} of {overall.EligibleVoters:N0} eligible", "bi-people", "success"),
                new KpiCard("Seats decided", $"{groups.Count(g => g.Winner is not null)} / {groups.Count}", "Constituencies with a winner", "bi-trophy", "warning"),
                new KpiCard("Ties", groups.Count(g => g.IsTie).ToString(), "No seat awarded on a tie", "bi-distribute-horizontal", "secondary")
            ]
        };

        return OperationResult<ConstituencyResultsViewModel>.Ok(model);
    }

    public async Task<OperationResult<PartySeatsViewModel>> GetPartySeatsPageAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var header = await GetHeaderAsync(electionId, cancellationToken);
        if (header is null)
        {
            return OperationResult<PartySeatsViewModel>.Fail("The election was not found.");
        }

        var seats = await GetPartySeatsAsync(electionId, cancellationToken);
        if (!seats.Succeeded)
        {
            return OperationResult<PartySeatsViewModel>.Fail(seats.Message);
        }

        var results = await GetConstituencyResultsAsync(electionId, null, cancellationToken);

        return OperationResult<PartySeatsViewModel>.Ok(new PartySeatsViewModel
        {
            Election = header,
            Rows = seats.Value!,
            TotalSeats = results.Succeeded ? results.Value!.Select(r => r.ConstituencyId).Distinct().Count() : 0
        });
    }

    public async Task<OperationResult<TurnoutViewModel>> GetTurnoutPageAsync(int electionId, string groupBy, CancellationToken cancellationToken = default)
    {
        var header = await GetHeaderAsync(electionId, cancellationToken);
        if (header is null)
        {
            return OperationResult<TurnoutViewModel>.Fail("The election was not found.");
        }

        var group = NormalizeGroupBy(groupBy);
        var rows = await GetTurnoutAsync(electionId, group, cancellationToken);
        if (!rows.Succeeded)
        {
            return OperationResult<TurnoutViewModel>.Fail(rows.Message);
        }

        var overall = group == "Overall" ? rows : await GetTurnoutAsync(electionId, "Overall", cancellationToken);

        return OperationResult<TurnoutViewModel>.Ok(new TurnoutViewModel
        {
            Election = header,
            GroupBy = group,
            Rows = rows.Value!,
            Overall = overall.Succeeded ? overall.Value!.FirstOrDefault() : null
        });
    }

    /* ------------------------------------------------------------------ Helpers */

    public static string NormalizeGroupBy(string? groupBy) =>
        GroupByOptions.FirstOrDefault(o => string.Equals(o, groupBy, StringComparison.OrdinalIgnoreCase)) ?? "Province";

    private static List<ConstituencyResultGroup> BuildGroups(List<ConstituencyResultRow> rows) =>
        rows.GroupBy(r => r.ConstituencyId)
            .Select(g =>
            {
                var ordered = g.OrderBy(r => r.VoteRank).ThenBy(r => r.CandidateName).ToList();
                var first = ordered[0];
                return new ConstituencyResultGroup
                {
                    ConstituencyId = first.ConstituencyId,
                    ConstituencyCode = first.ConstituencyCode,
                    CityName = first.CityName,
                    ProvinceName = first.ProvinceName,
                    TotalVotes = first.ConstituencyTotalVotes,
                    IsTie = ordered.Any(r => r.IsTie),
                    Winner = ordered.FirstOrDefault(r => r.IsWinner),
                    Rows = ordered
                };
            })
            .OrderBy(g => g.ConstituencyCode.Split('-')[0])
            .ThenBy(g => LocationService.CodeNumber(g.ConstituencyCode))
            .ToList();

    private static SqlParameter IntParameter(string name, int? value) =>
        new(name, SqlDbType.Int) { Value = value.HasValue ? (object)value.Value : DBNull.Value };

    private async Task<OperationResult<List<T>>> RunAsync<T>(string sql, SqlParameter[] parameters, CancellationToken cancellationToken)
    {
        try
        {
            var rows = await db.Database.SqlQueryRaw<T>(sql, parameters.Cast<object>().ToArray()).ToListAsync(cancellationToken);
            return OperationResult<List<T>>.Ok(rows);
        }
        catch (Exception ex) when (SqlErrors.Number(ex) == 50020)
        {
            return OperationResult<List<T>>.Fail(NotClosedMessage);
        }
    }
}
