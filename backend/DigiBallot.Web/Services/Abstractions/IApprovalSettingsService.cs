using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Reads and saves how voters are approved after they verify their email (Instant, Delayed or Manual).</summary>
public interface IApprovalSettingsService
{
    /// <summary>The stored rule, or <see cref="ApprovalSettings.Default"/> when nothing is stored.</summary>
    Task<ApprovalSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves the rule. Only the administrator can reach this (the controller is Admin-only).</summary>
    Task<OperationResult> SaveAsync(ApprovalSettings settings, CancellationToken cancellationToken = default);
}
