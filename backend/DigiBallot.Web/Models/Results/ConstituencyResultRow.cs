namespace DigiBallot.Web.Models.Results;

/// <summary>
/// One row returned by sp_GetConstituencyResults (columns of vw_ConstituencyResults).
/// Property names and types match the procedure's columns exactly, for Database.SqlQuery.
/// </summary>
public sealed class ConstituencyResultRow
{
    public int ElectionId { get; set; }
    public int ConstituencyId { get; set; }
    public string ConstituencyCode { get; set; } = string.Empty;
    public int CityId { get; set; }
    public string CityName { get; set; } = string.Empty;
    public int ProvinceId { get; set; }
    public string ProvinceName { get; set; } = string.Empty;
    public int CandidateId { get; set; }
    public string CandidateName { get; set; } = string.Empty;
    public int? PartyId { get; set; }
    public string PartyName { get; set; } = string.Empty;
    public int Votes { get; set; }
    public int ConstituencyTotalVotes { get; set; }
    public decimal VotePercent { get; set; }
    public int VoteRank { get; set; }
    public bool IsWinner { get; set; }
    public bool IsTie { get; set; }
    public int? WinningMargin { get; set; }
}
