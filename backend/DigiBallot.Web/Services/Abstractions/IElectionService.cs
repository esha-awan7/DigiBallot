using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M5: elections, their manual status changes and voter eligibility.</summary>
public interface IElectionService
{
    Task<List<ElectionListItem>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ElectionDetailsViewModel?> GetDetailsAsync(int electionId, CancellationToken cancellationToken = default);
    Task<ElectionFormViewModel?> GetForEditAsync(int electionId, CancellationToken cancellationToken = default);

    /// <summary>Creates the election and makes every Approved voter eligible (decision D3).</summary>
    Task<OperationResult<int>> CreateAsync(ElectionFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateAsync(ElectionFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteAsync(int electionId, CancellationToken cancellationToken = default);

    Task<OperationResult> OpenAsync(int electionId, CancellationToken cancellationToken = default);
    Task<OperationResult> CloseAsync(int electionId, CancellationToken cancellationToken = default);

    Task<EligibilityViewModel?> GetEligibilityAsync(int electionId, string? search, int page, CancellationToken cancellationToken = default);

    /// <summary>Adds every Approved voter who is not yet eligible (system assignment, F-45).</summary>
    Task<OperationResult> AssignAllApprovedAsync(int electionId, CancellationToken cancellationToken = default);
    Task<OperationResult> AddEligibilityAsync(int electionId, string sampleCnic, CancellationToken cancellationToken = default);
    Task<OperationResult> RemoveEligibilityAsync(int electionId, int voterId, CancellationToken cancellationToken = default);

    Task<List<LookupItem>> GetLookupAsync(CancellationToken cancellationToken = default);
}
