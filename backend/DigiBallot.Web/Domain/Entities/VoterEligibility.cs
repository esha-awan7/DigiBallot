namespace DigiBallot.Web.Domain.Entities;

/// <summary>Records that a voter may vote in an election. Key: (VoterId, ElectionId). Table: VoterEligibility.</summary>
public class VoterEligibility
{
    public int VoterId { get; set; }

    public int ElectionId { get; set; }

    public Voter Voter { get; set; } = null!;

    public Election Election { get; set; } = null!;
}
