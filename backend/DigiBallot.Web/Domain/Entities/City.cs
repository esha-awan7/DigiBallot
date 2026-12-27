namespace DigiBallot.Web.Domain.Entities;

/// <summary>A city inside one province. Parent of constituencies. Table: Cities.</summary>
public class City
{
    public int CityId { get; set; }

    public int ProvinceId { get; set; }

    public string CityName { get; set; } = string.Empty;

    public Province Province { get; set; } = null!;

    public ICollection<Constituency> Constituencies { get; set; } = new List<Constituency>();
}
