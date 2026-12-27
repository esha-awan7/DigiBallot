using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// A person standing in one constituency of one election. PartyId null = independent. Table: Candidates.
/// Only Approved candidates appear on the ballot and are accepted by sp_CastVote.
/// </summary>
public class Candidate
{
    public int CandidateId { get; set; }

    public int ElectionId { get; set; }

    public int ConstituencyId { get; set; }

    public int? PartyId { get; set; }

    public string FullName { get; set; } = string.Empty;

    /// <summary>Changes only through <see cref="Approve"/> and <see cref="Reject"/>.</summary>
    public ReviewStatus ScrutinyStatus { get; private set; } = ReviewStatus.Pending;

    public Election Election { get; set; } = null!;

    public Constituency Constituency { get; set; } = null!;

    public PoliticalParty? Party { get; set; }

    public bool IsIndependent => PartyId is null;

    public void Approve()
    {
        if (ScrutinyStatus == ReviewStatus.Approved)
        {
            throw new DomainRuleException("This candidate is already approved.");
        }

        ScrutinyStatus = ReviewStatus.Approved;
    }

    public void Reject()
    {
        if (ScrutinyStatus == ReviewStatus.Rejected)
        {
            throw new DomainRuleException("This candidate is already rejected.");
        }

        ScrutinyStatus = ReviewStatus.Rejected;
    }
}
