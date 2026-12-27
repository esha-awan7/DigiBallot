using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Models;

/// <summary>The voter's own profile page (F-50).</summary>
public sealed class VoterProfileViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SampleCnic { get; set; } = string.Empty;
    public string UnionCouncil { get; set; } = string.Empty;
    public string PollingStationNo { get; set; } = string.Empty;
    public ReviewStatus ApprovalStatus { get; set; }
    public bool IsEmailVerified { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ProvinceName { get; set; }
    public string? NaCode { get; set; }
    public string? NaCity { get; set; }
    public string? PaCode { get; set; }
    public string? PaCity { get; set; }
    public int ActiveElectionsToVote { get; set; }
    public List<VoterElectionStatus> Elections { get; set; } = [];

    /// <summary>Seconds left until the automatic approval, when the "After a delay" mode applies to this voter; otherwise null.</summary>
    public int? AutoApproveInSeconds { get; set; }

    public bool CanVote => IsEmailVerified && ApprovalStatus == ReviewStatus.Approved;
}

/// <summary>An Active election the voter is eligible for (F-47).</summary>
public sealed record MyElectionItem(
    int ElectionId,
    string Title,
    ElectionType Type,
    DateTime StartDate,
    DateTime EndDate,
    string? ConstituencyCode,
    int CandidateCount,
    bool HasVoted);

public sealed class VotingIndexViewModel
{
    public bool CanVote { get; set; }
    public string? BlockReason { get; set; }
    public List<MyElectionItem> Elections { get; set; } = [];
}

public sealed record BallotCandidate(int CandidateId, string FullName, string PartyName, string? Symbol, bool IsIndependent);

/// <summary>The ballot: only Approved candidates of the voter's own constituency (F-48).</summary>
public sealed class BallotViewModel
{
    public int ElectionId { get; set; }
    public string ElectionTitle { get; set; } = string.Empty;
    public ElectionType ElectionType { get; set; }
    public string ConstituencyCode { get; set; } = string.Empty;
    public string CityName { get; set; } = string.Empty;
    public List<BallotCandidate> Candidates { get; set; } = [];
}

/// <summary>Confirmation step before the vote is cast (F-49).</summary>
public sealed class ConfirmVoteViewModel
{
    public int ElectionId { get; set; }
    public int CandidateId { get; set; }
    public string ElectionTitle { get; set; } = string.Empty;
    public string ConstituencyCode { get; set; } = string.Empty;
    public string CandidateName { get; set; } = string.Empty;
    public string PartyName { get; set; } = string.Empty;
    public string? Symbol { get; set; }
}
