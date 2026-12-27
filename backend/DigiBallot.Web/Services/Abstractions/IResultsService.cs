using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Models.Results;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M7: results of Closed elections, read only through the result stored procedures.</summary>
public interface IResultsService
{
    Task<ResultsIndexViewModel> GetClosedElectionsAsync(CancellationToken cancellationToken = default);
    Task<ElectionHeader?> GetHeaderAsync(int electionId, CancellationToken cancellationToken = default);

    Task<OperationResult<List<ConstituencyResultRow>>> GetConstituencyResultsAsync(int electionId, int? constituencyId = null, CancellationToken cancellationToken = default);
    Task<OperationResult<List<PartySeatRow>>> GetPartySeatsAsync(int electionId, CancellationToken cancellationToken = default);

    /// <summary>groupBy is Overall, Province, City or Constituency.</summary>
    Task<OperationResult<List<TurnoutRow>>> GetTurnoutAsync(int electionId, string groupBy, CancellationToken cancellationToken = default);

    Task<OperationResult<ConstituencyResultsViewModel>> GetConstituencyPageAsync(int electionId, int? constituencyId, CancellationToken cancellationToken = default);
    Task<OperationResult<PartySeatsViewModel>> GetPartySeatsPageAsync(int electionId, CancellationToken cancellationToken = default);
    Task<OperationResult<TurnoutViewModel>> GetTurnoutPageAsync(int electionId, string groupBy, CancellationToken cancellationToken = default);
}
