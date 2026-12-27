using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M2: provinces, cities and constituencies, plus the drop-down lists that use them.</summary>
public interface ILocationService
{
    Task<List<ProvinceListItem>> GetProvincesAsync(CancellationToken cancellationToken = default);
    Task<ProvinceFormViewModel?> GetProvinceAsync(int provinceId, CancellationToken cancellationToken = default);
    Task<OperationResult> SaveProvinceAsync(ProvinceFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteProvinceAsync(int provinceId, CancellationToken cancellationToken = default);

    Task<List<CityListItem>> GetCitiesAsync(int? provinceId, CancellationToken cancellationToken = default);
    Task<CityFormViewModel?> GetCityAsync(int cityId, CancellationToken cancellationToken = default);
    Task<OperationResult> SaveCityAsync(CityFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteCityAsync(int cityId, CancellationToken cancellationToken = default);

    Task<List<ConstituencyListItem>> GetConstituenciesAsync(int? provinceId, ConstituencyType? type, CancellationToken cancellationToken = default);
    Task<ConstituencyFormViewModel?> GetConstituencyAsync(int constituencyId, CancellationToken cancellationToken = default);
    Task<OperationResult> SaveConstituencyAsync(ConstituencyFormViewModel model, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteConstituencyAsync(int constituencyId, CancellationToken cancellationToken = default);

    Task<List<LookupItem>> GetProvinceLookupAsync(CancellationToken cancellationToken = default);
    Task<List<LookupItem>> GetCityLookupAsync(int? provinceId, CancellationToken cancellationToken = default);

    /// <summary>Constituencies of one type, optionally limited to a city; grouped by province and city for drop-downs.</summary>
    Task<List<LookupItem>> GetConstituencyLookupAsync(ConstituencyType type, int? cityId = null, CancellationToken cancellationToken = default);
}
