namespace DigiBallot.Web.Domain.Entities;

/// <summary>A sample province or territory. Parent of cities. Table: Provinces.</summary>
public class Province
{
    public int ProvinceId { get; set; }

    public string ProvinceName { get; set; } = string.Empty;

    public string ProvinceCode { get; set; } = string.Empty;

    public ICollection<City> Cities { get; set; } = new List<City>();
}
