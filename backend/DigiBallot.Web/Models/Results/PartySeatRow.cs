namespace DigiBallot.Web.Models.Results;

/// <summary>One row returned by sp_GetPartySeats. PartyId is null for the Independent row.</summary>
public sealed class PartySeatRow
{
    public int? PartyId { get; set; }
    public string PartyName { get; set; } = string.Empty;
    public int Seats { get; set; }
}
