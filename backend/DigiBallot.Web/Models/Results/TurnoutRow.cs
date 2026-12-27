namespace DigiBallot.Web.Models.Results;

/// <summary>One row returned by sp_GetTurnout (overall, or per province, city or constituency).</summary>
public sealed class TurnoutRow
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int EligibleVoters { get; set; }
    public int VotesCast { get; set; }
    public decimal TurnoutPercent { get; set; }
}
