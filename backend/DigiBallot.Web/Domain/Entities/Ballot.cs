namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// Records WHAT was voted. Table: Ballots.
/// There is deliberately no voter reference here: this is the ballot-privacy design.
/// The application login has no rights on this table; votes are written and counted only by stored procedures.
/// </summary>
public class Ballot
{
    public int BallotId { get; set; }

    public int ElectionId { get; set; }

    public int CandidateId { get; set; }

    public DateTime CastAt { get; set; }
}
