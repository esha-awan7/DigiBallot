using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Domain.Entities;

/// <summary>The voter profile of a voter user (sample CNIC, union council, polling station). Table: Voters.</summary>
public class Voter
{
    public int VoterId { get; set; }

    public int UserId { get; set; }

    public string SampleCnic { get; set; } = string.Empty;

    public string UnionCouncil { get; set; } = string.Empty;

    public string PollingStationNo { get; set; } = string.Empty;

    /// <summary>Changes only through <see cref="Approve"/> and <see cref="Reject"/>.</summary>
    public ReviewStatus ApprovalStatus { get; private set; } = ReviewStatus.Pending;

    public User User { get; set; } = null!;

    public ICollection<VoterConstituency> Constituencies { get; set; } = new List<VoterConstituency>();

    public ICollection<VoterEligibility> Eligibilities { get; set; } = new List<VoterEligibility>();

    public bool IsApproved => ApprovalStatus == ReviewStatus.Approved;

    public void Approve()
    {
        if (ApprovalStatus == ReviewStatus.Approved)
        {
            throw new DomainRuleException("This voter is already approved.");
        }

        ApprovalStatus = ReviewStatus.Approved;
    }

    public void Reject()
    {
        if (ApprovalStatus == ReviewStatus.Rejected)
        {
            throw new DomainRuleException("This voter is already rejected.");
        }

        ApprovalStatus = ReviewStatus.Rejected;
    }
}
