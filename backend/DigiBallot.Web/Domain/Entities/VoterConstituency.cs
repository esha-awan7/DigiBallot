using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// One constituency slot of a voter: one NA and one PA per voter. Table: VoterConstituencies.
/// Key: (VoterId, ConstituencyType). The database refuses a slot whose type differs from the constituency's type.
/// </summary>
public class VoterConstituency
{
    public int VoterId { get; set; }

    public ConstituencyType ConstituencyType { get; set; }

    public int ConstituencyId { get; set; }

    public Voter Voter { get; set; } = null!;

    public Constituency Constituency { get; set; } = null!;
}
