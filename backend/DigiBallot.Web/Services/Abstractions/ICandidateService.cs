using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>
/// Module M4 (part 2): candidates and scrutiny. Every change is allowed only while the
/// election is Upcoming (decision D5), and the constituency type must match the election (decision D6).
/// </summary>
public interface ICandidateService
{
    Task<CandidateIndexViewModel> GetIndexAsync(int? electionId, ReviewStatus? status, CancellationToken cancellationToken = default);
    Task<OperationResult<CandidateFormViewModel>> GetNewFormAsync(int electionId, CancellationToken cancellationToken = default);
    Task<CandidateFormViewModel?> GetForEditAsync(int candidateId, CancellationToken cancellationToken = default);
    Task FillOptionsAsync(CandidateFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> SaveAsync(CandidateFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteAsync(int candidateId, CancellationToken cancellationToken = default);
    Task<OperationResult> ApproveAsync(int candidateId, CancellationToken cancellationToken = default);
    Task<OperationResult> RejectAsync(int candidateId, CancellationToken cancellationToken = default);
    Task<int?> GetElectionIdAsync(int candidateId, CancellationToken cancellationToken = default);
}
