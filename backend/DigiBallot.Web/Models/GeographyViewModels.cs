using System.ComponentModel.DataAnnotations;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models.Common;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DigiBallot.Web.Models;

public sealed class ProvinceFormViewModel
{
    public int ProvinceId { get; set; }

    [Required(ErrorMessage = "Please enter the province name.")]
    [StringLength(50, ErrorMessage = "Province name can be at most 50 characters.")]
    [Display(Name = "Province name")]
    public string ProvinceName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter a short code.")]
    [RegularExpression("^[A-Za-z]{2,5}$", ErrorMessage = "The code is 2 to 5 letters, for example PB.")]
    [Display(Name = "Province code")]
    public string ProvinceCode { get; set; } = string.Empty;

    public bool IsEdit => ProvinceId > 0;
}

public sealed record ProvinceListItem(int ProvinceId, string ProvinceName, string ProvinceCode, int CityCount, int ConstituencyCount);

public sealed class CityFormViewModel
{
    public int CityId { get; set; }

    [Required(ErrorMessage = "Please select a province.")]
    [Display(Name = "Province")]
    public int? ProvinceId { get; set; }

    [Required(ErrorMessage = "Please enter the city name.")]
    [StringLength(60, ErrorMessage = "City name can be at most 60 characters.")]
    [Display(Name = "City name")]
    public string CityName { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public List<LookupItem> Provinces { get; set; } = [];

    public bool IsEdit => CityId > 0;
}

public sealed record CityListItem(int CityId, string CityName, string ProvinceName, int ConstituencyCount);

public sealed class CityIndexViewModel
{
    public int? ProvinceId { get; set; }
    public List<LookupItem> Provinces { get; set; } = [];
    public List<CityListItem> Cities { get; set; } = [];
}

public sealed class ConstituencyFormViewModel
{
    public int ConstituencyId { get; set; }

    [Required(ErrorMessage = "Please select a city.")]
    [Display(Name = "City")]
    public int? CityId { get; set; }

    [Required(ErrorMessage = "Please select the type.")]
    [Display(Name = "Type")]
    public ConstituencyType? Type { get; set; }

    [Required(ErrorMessage = "Please enter the code.")]
    [StringLength(20, ErrorMessage = "Code can be at most 20 characters.")]
    [RegularExpression(@"^(NA|PA|Local)-[A-Za-z0-9]+$", ErrorMessage = "Use the form NA-5, PA-12 or Local-3.")]
    [Display(Name = "Code")]
    public string Code { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public List<LookupItem> Cities { get; set; } = [];

    public bool IsEdit => ConstituencyId > 0;
}

public sealed record ConstituencyListItem(
    int ConstituencyId,
    string Code,
    ConstituencyType Type,
    string CityName,
    string ProvinceName,
    int VoterCount,
    int CandidateCount);

public sealed class ConstituencyIndexViewModel
{
    public int? ProvinceId { get; set; }
    public ConstituencyType? Type { get; set; }
    public List<LookupItem> Provinces { get; set; } = [];
    public List<ConstituencyListItem> Constituencies { get; set; } = [];
}
