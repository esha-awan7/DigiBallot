using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M3: voter administration and the voter's own profile.</summary>
public interface IVoterService
{
    Task<VoterIndexViewModel> SearchAsync(string? search, ReviewStatus? status, int page, CancellationToken cancellationToken = default);
    Task<VoterDetailsViewModel?> GetDetailsAsync(int voterId, CancellationToken cancellationToken = default);
    Task<VoterEditViewModel?> GetForEditAsync(int voterId, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateAsync(VoterEditViewModel model, CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies the approval mode right after a voter verifies their email: Instant approves at once, Delayed and Manual leave the
    /// voter Pending. The returned message tells the voter what happens next.
    /// </summary>
    Task<OperationResult> ApplyApprovalPolicyAfterVerificationAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>Approves every Pending voter whose delay has passed (Delayed mode only). Returns how many were approved.</summary>
    Task<int> ApproveDueAsync(CancellationToken cancellationToken = default);

    /// <summary>Approves a verified voter and makes them eligible for every non-Closed election (decision D3).</summary>
    Task<OperationResult> ApproveAsync(int voterId, CancellationToken cancellationToken = default);

    /// <summary>Rejects a voter and removes eligibility for non-Closed elections they have not voted in.</summary>
    Task<OperationResult> RejectAsync(int voterId, CancellationToken cancellationToken = default);

    /// <summary>Hard delete (decision D7). Refused by the database if the voter has voted.</summary>
    Task<OperationResult> DeleteAsync(int voterId, CancellationToken cancellationToken = default);

    /// <summary>Lists for the edit form drop-downs.</summary>
    Task FillOptionsAsync(VoterEditViewModel model, CancellationToken cancellationToken = default);

    /// <summary>The signed-in voter's own profile (F-50). Only ever called with the voter id from the cookie.</summary>
    Task<VoterProfileViewModel?> GetProfileAsync(int voterId, CancellationToken cancellationToken = default);
}
