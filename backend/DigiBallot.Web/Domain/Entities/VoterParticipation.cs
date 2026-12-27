namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// Records THAT a voter voted in an election - never for whom. Table: VoterParticipation.
/// No timestamp and no candidate, on purpose. Written only by sp_CastVote (the app login has SELECT only).
/// </summary>
public class VoterParticipation
{
    public int ParticipationId { get; set; }

    public int VoterId { get; set; }

    public int ElectionId { get; set; }
}
