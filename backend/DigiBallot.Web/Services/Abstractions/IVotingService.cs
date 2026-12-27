using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M6: what a voter may vote in, the ballot, and casting the vote through sp_CastVote.</summary>
public interface IVotingService
{
    Task<VotingIndexViewModel> GetMyElectionsAsync(int voterId, CancellationToken cancellationToken = default);
    Task<OperationResult<BallotViewModel>> GetBallotAsync(int voterId, int electionId, CancellationToken cancellationToken = default);
    Task<OperationResult<ConfirmVoteViewModel>> GetConfirmationAsync(int voterId, int electionId, int candidateId, CancellationToken cancellationToken = default);

    /// <summary>Calls sp_CastVote and maps its error numbers 50001-50007 (and 50010) to friendly messages.</summary>
    Task<OperationResult> CastVoteAsync(int voterId, int electionId, int candidateId, CancellationToken cancellationToken = default);
}
