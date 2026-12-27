using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// A National or Provincial election. Table: Elections.
/// Status moves only Upcoming -> Active -> Closed, through <see cref="Open"/> and <see cref="Close"/>.
/// </summary>
public class Election
{
    public int ElectionId { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>Mapped to the column ElectionType.</summary>
    public ElectionType Type { get; set; }

    /// <summary>Pakistan wall-clock time, shown as entered.</summary>
    public DateTime StartDate { get; set; }

    /// <summary>Pakistan wall-clock time, shown as entered.</summary>
    public DateTime EndDate { get; set; }

    public ElectionStatus Status { get; private set; } = ElectionStatus.Upcoming;

    public ICollection<Candidate> Candidates { get; set; } = new List<Candidate>();

    public ICollection<VoterEligibility> Eligibilities { get; set; } = new List<VoterEligibility>();

    /// <summary>Details, candidates and scrutiny may change only before the election opens (decision D5).</summary>
    public bool IsEditable => Status == ElectionStatus.Upcoming;

    /// <summary>National elections use NA constituencies, Provincial elections use PA constituencies (decision D6).</summary>
    public ConstituencyType RequiredConstituencyType =>
        Type == ElectionType.National ? ConstituencyType.NA : ConstituencyType.PA;

    public void Open()
    {
        if (Status != ElectionStatus.Upcoming)
        {
            throw new DomainRuleException("Only an Upcoming election can be opened.");
        }

        Status = ElectionStatus.Active;
    }

    public void Close()
    {
        if (Status != ElectionStatus.Active)
        {
            throw new DomainRuleException("Only an Active election can be closed.");
        }

        Status = ElectionStatus.Closed;
    }

    /// <summary>Maps an election type to the constituency type its candidates and voters must use.</summary>
    public static ConstituencyType RequiredTypeFor(ElectionType type) =>
        type == ElectionType.National ? ConstituencyType.NA : ConstituencyType.PA;
}
