namespace DigiBallot.Web.Domain.Entities;

/// <summary>A fictional political party with a text symbol name. Table: PoliticalParties.</summary>
public class PoliticalParty
{
    public int PartyId { get; set; }

    public string PartyName { get; set; } = string.Empty;

    public string Symbol { get; set; } = string.Empty;

    public ICollection<Candidate> Candidates { get; set; } = new List<Candidate>();
}
