namespace DigiBallot.Web.Domain.Enums;

/// <summary>
/// Type of a constituency (halqa). NA = National Assembly, PA = Provincial Assembly.
/// Local exists in the design only (local-government elections are out of scope).
/// </summary>
public enum ConstituencyType
{
    NA,
    PA,
    Local
}
