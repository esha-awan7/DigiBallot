namespace DigiBallot.Web.Domain.Enums;

/// <summary>Election lifecycle. Moves only forward: Upcoming -> Active -> Closed (decision D4).</summary>
public enum ElectionStatus
{
    Upcoming,
    Active,
    Closed
}
