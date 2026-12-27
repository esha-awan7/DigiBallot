namespace DigiBallot.Web.Domain.Enums;

/// <summary>
/// Admin review outcome. Used for Voters.ApprovalStatus and Candidates.ScrutinyStatus
/// (one enum, same three values).
/// </summary>
public enum ReviewStatus
{
    Pending,
    Approved,
    Rejected
}
