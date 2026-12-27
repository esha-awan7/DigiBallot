using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// A constituency (halqa) such as NA-1 or PA-3. Belongs to one main city. Table: Constituencies.
/// The type is fixed after creation: it is part of the key that voter slots point to.
/// </summary>
public class Constituency
{
    public int ConstituencyId { get; set; }

    public int CityId { get; set; }

    public string Code { get; set; } = string.Empty;

    /// <summary>Mapped to the column ConstituencyType.</summary>
    public ConstituencyType Type { get; set; }

    public City City { get; set; } = null!;

    public ICollection<Candidate> Candidates { get; set; } = new List<Candidate>();

    /// <summary>The code must start with the type, for example "NA-" for an NA constituency.</summary>
    public static bool CodeMatchesType(string code, ConstituencyType type) =>
        code.StartsWith(type + "-", StringComparison.OrdinalIgnoreCase) && code.Length > type.ToString().Length + 1;
}
