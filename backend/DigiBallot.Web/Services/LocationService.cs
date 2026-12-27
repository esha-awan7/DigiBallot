using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>Module M2: Province -> City -> Constituency hierarchy (F-36 to F-38).</summary>
public sealed class LocationService(DigiBallotDbContext db) : ILocationService
{
    /* ------------------------------------------------------------------ Provinces */

    public Task<List<ProvinceListItem>> GetProvincesAsync(CancellationToken cancellationToken = default) =>
        db.Provinces.AsNoTracking()
            .OrderBy(p => p.ProvinceName)
            .Select(p => new ProvinceListItem(
                p.ProvinceId,
                p.ProvinceName,
                p.ProvinceCode,
                p.Cities.Count(),
                p.Cities.SelectMany(c => c.Constituencies).Count()))
            .ToListAsync(cancellationToken);

    public Task<ProvinceFormViewModel?> GetProvinceAsync(int provinceId, CancellationToken cancellationToken = default) =>
        db.Provinces.AsNoTracking()
            .Where(p => p.ProvinceId == provinceId)
            .Select(p => new ProvinceFormViewModel { ProvinceId = p.ProvinceId, ProvinceName = p.ProvinceName, ProvinceCode = p.ProvinceCode })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<OperationResult> SaveProvinceAsync(ProvinceFormViewModel model, CancellationToken cancellationToken = default)
    {
        var name = model.ProvinceName.Trim();
        var code = model.ProvinceCode.Trim().ToUpperInvariant();

        if (await db.Provinces.AnyAsync(p => p.ProvinceId != model.ProvinceId && (p.ProvinceName == name || p.ProvinceCode == code), cancellationToken))
        {
            return OperationResult.Fail("Another province already uses this name or code.");
        }

        Province? province;
        if (model.IsEdit)
        {
            province = await db.Provinces.FirstOrDefaultAsync(p => p.ProvinceId == model.ProvinceId, cancellationToken);
            if (province is null)
            {
                return OperationResult.Fail("The province was not found.");
            }
        }
        else
        {
            province = new Province();
            db.Provinces.Add(province);
        }

        province.ProvinceName = name;
        province.ProvinceCode = code;

        return await SaveAsync($"Province '{name}' saved.", "Another province already uses this name or code.", cancellationToken);
    }

    public async Task<OperationResult> DeleteProvinceAsync(int provinceId, CancellationToken cancellationToken = default)
    {
        var province = await db.Provinces.FirstOrDefaultAsync(p => p.ProvinceId == provinceId, cancellationToken);
        if (province is null)
        {
            return OperationResult.Fail("The province was not found.");
        }

        db.Provinces.Remove(province);
        return await DeleteAsync($"Province '{province.ProvinceName}' deleted.",
            "This province still has cities. Delete its cities first.", cancellationToken);
    }

    /* ------------------------------------------------------------------ Cities */

    public async Task<List<CityListItem>> GetCitiesAsync(int? provinceId, CancellationToken cancellationToken = default)
    {
        var query = db.Cities.AsNoTracking();
        if (provinceId.HasValue)
        {
            query = query.Where(c => c.ProvinceId == provinceId.Value);
        }

        return await query
            .OrderBy(c => c.Province.ProvinceName).ThenBy(c => c.CityName)
            .Select(c => new CityListItem(c.CityId, c.CityName, c.Province.ProvinceName, c.Constituencies.Count()))
            .ToListAsync(cancellationToken);
    }

    public async Task<CityFormViewModel?> GetCityAsync(int cityId, CancellationToken cancellationToken = default)
    {
        var model = await db.Cities.AsNoTracking()
            .Where(c => c.CityId == cityId)
            .Select(c => new CityFormViewModel { CityId = c.CityId, ProvinceId = c.ProvinceId, CityName = c.CityName })
            .FirstOrDefaultAsync(cancellationToken);

        if (model is not null)
        {
            model.Provinces = await GetProvinceLookupAsync(cancellationToken);
        }

        return model;
    }

    public async Task<OperationResult> SaveCityAsync(CityFormViewModel model, CancellationToken cancellationToken = default)
    {
        var name = model.CityName.Trim();
        var provinceId = model.ProvinceId!.Value;

        if (!await db.Provinces.AnyAsync(p => p.ProvinceId == provinceId, cancellationToken))
        {
            return OperationResult.Fail("Please select a valid province.");
        }

        if (await db.Cities.AnyAsync(c => c.CityId != model.CityId && c.ProvinceId == provinceId && c.CityName == name, cancellationToken))
        {
            return OperationResult.Fail("This province already has a city with that name.");
        }

        City? city;
        if (model.IsEdit)
        {
            city = await db.Cities.FirstOrDefaultAsync(c => c.CityId == model.CityId, cancellationToken);
            if (city is null)
            {
                return OperationResult.Fail("The city was not found.");
            }

            if (city.ProvinceId != provinceId &&
                await db.VoterConstituencies.AnyAsync(vc => vc.Constituency.CityId == city.CityId, cancellationToken))
            {
                return OperationResult.Fail("This city has registered voters, so it cannot move to another province.");
            }
        }
        else
        {
            city = new City();
            db.Cities.Add(city);
        }

        city.ProvinceId = provinceId;
        city.CityName = name;

        return await SaveAsync($"City '{name}' saved.", "This province already has a city with that name.", cancellationToken);
    }

    public async Task<OperationResult> DeleteCityAsync(int cityId, CancellationToken cancellationToken = default)
    {
        var city = await db.Cities.FirstOrDefaultAsync(c => c.CityId == cityId, cancellationToken);
        if (city is null)
        {
            return OperationResult.Fail("The city was not found.");
        }

        db.Cities.Remove(city);
        return await DeleteAsync($"City '{city.CityName}' deleted.",
            "This city still has constituencies. Delete its constituencies first.", cancellationToken);
    }

    /* ------------------------------------------------------------------ Constituencies */

    public async Task<List<ConstituencyListItem>> GetConstituenciesAsync(int? provinceId, ConstituencyType? type, CancellationToken cancellationToken = default)
    {
        var query = db.Constituencies.AsNoTracking();
        if (provinceId.HasValue)
        {
            query = query.Where(c => c.City.ProvinceId == provinceId.Value);
        }

        if (type.HasValue)
        {
            query = query.Where(c => c.Type == type.Value);
        }

        var rows = await query
            .Select(c => new
            {
                c.ConstituencyId,
                c.Code,
                c.Type,
                c.City.CityName,
                c.City.Province.ProvinceName,
                VoterCount = db.VoterConstituencies.Count(vc => vc.ConstituencyId == c.ConstituencyId),
                CandidateCount = c.Candidates.Count()
            })
            .ToListAsync(cancellationToken);

        /* Natural order: NA-2 before NA-10. */
        return rows
            .OrderBy(r => r.Type)
            .ThenBy(r => CodeNumber(r.Code))
            .ThenBy(r => r.Code)
            .Select(r => new ConstituencyListItem(r.ConstituencyId, r.Code, r.Type, r.CityName, r.ProvinceName, r.VoterCount, r.CandidateCount))
            .ToList();
    }

    public async Task<ConstituencyFormViewModel?> GetConstituencyAsync(int constituencyId, CancellationToken cancellationToken = default)
    {
        var model = await db.Constituencies.AsNoTracking()
            .Where(c => c.ConstituencyId == constituencyId)
            .Select(c => new ConstituencyFormViewModel { ConstituencyId = c.ConstituencyId, CityId = c.CityId, Code = c.Code, Type = c.Type })
            .FirstOrDefaultAsync(cancellationToken);

        if (model is not null)
        {
            model.Cities = await GetCityLookupAsync(null, cancellationToken);
        }

        return model;
    }

    public async Task<OperationResult> SaveConstituencyAsync(ConstituencyFormViewModel model, CancellationToken cancellationToken = default)
    {
        var cityId = model.CityId!.Value;
        var city = await db.Cities.AsNoTracking().FirstOrDefaultAsync(c => c.CityId == cityId, cancellationToken);
        if (city is null)
        {
            return OperationResult.Fail("Please select a valid city.");
        }

        Constituency? constituency;
        if (model.IsEdit)
        {
            constituency = await db.Constituencies.Include(c => c.City)
                .FirstOrDefaultAsync(c => c.ConstituencyId == model.ConstituencyId, cancellationToken);
            if (constituency is null)
            {
                return OperationResult.Fail("The constituency was not found.");
            }

            if (constituency.City.ProvinceId != city.ProvinceId)
            {
                return OperationResult.Fail("A constituency can only move to a city in the same province.");
            }
        }
        else
        {
            constituency = new Constituency { Type = model.Type!.Value };
            db.Constituencies.Add(constituency);
        }

        /* The type never changes after creation: voter slots and candidates depend on it. */
        var code = NormalizeCode(model.Code, constituency.Type);
        if (!Constituency.CodeMatchesType(code, constituency.Type))
        {
            return OperationResult.Fail($"The code must start with \"{constituency.Type}-\", for example {constituency.Type}-5.");
        }

        if (await db.Constituencies.AnyAsync(c => c.ConstituencyId != model.ConstituencyId && c.Code == code, cancellationToken))
        {
            return OperationResult.Fail($"The code {code} is already used.");
        }

        constituency.Code = code;
        constituency.CityId = cityId;

        return await SaveAsync($"Constituency {code} saved.", $"The code {code} is already used.", cancellationToken);
    }

    public async Task<OperationResult> DeleteConstituencyAsync(int constituencyId, CancellationToken cancellationToken = default)
    {
        var constituency = await db.Constituencies.FirstOrDefaultAsync(c => c.ConstituencyId == constituencyId, cancellationToken);
        if (constituency is null)
        {
            return OperationResult.Fail("The constituency was not found.");
        }

        db.Constituencies.Remove(constituency);
        return await DeleteAsync($"Constituency {constituency.Code} deleted.",
            "This constituency still has voters or candidates, so it cannot be deleted.", cancellationToken);
    }

    /* ------------------------------------------------------------------ Drop-down lists */

    public Task<List<LookupItem>> GetProvinceLookupAsync(CancellationToken cancellationToken = default) =>
        db.Provinces.AsNoTracking()
            .OrderBy(p => p.ProvinceName)
            .Select(p => new LookupItem(p.ProvinceId, p.ProvinceName, null))
            .ToListAsync(cancellationToken);

    public async Task<List<LookupItem>> GetCityLookupAsync(int? provinceId, CancellationToken cancellationToken = default)
    {
        var query = db.Cities.AsNoTracking();
        if (provinceId.HasValue)
        {
            query = query.Where(c => c.ProvinceId == provinceId.Value);
        }

        return await query
            .OrderBy(c => c.Province.ProvinceName).ThenBy(c => c.CityName)
            .Select(c => new LookupItem(c.CityId, c.CityName, c.Province.ProvinceName))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<LookupItem>> GetConstituencyLookupAsync(ConstituencyType type, int? cityId = null, CancellationToken cancellationToken = default)
    {
        var query = db.Constituencies.AsNoTracking().Where(c => c.Type == type);
        if (cityId.HasValue)
        {
            query = query.Where(c => c.CityId == cityId.Value);
        }

        var rows = await query
            .Select(c => new { c.ConstituencyId, c.Code, c.City.CityName, c.City.Province.ProvinceName })
            .ToListAsync(cancellationToken);

        return rows
            .OrderBy(r => r.ProvinceName).ThenBy(r => CodeNumber(r.Code)).ThenBy(r => r.Code)
            .Select(r => new LookupItem(r.ConstituencyId, $"{r.Code} ({r.CityName})", r.ProvinceName))
            .ToList();
    }

    /* ------------------------------------------------------------------ Helpers */

    private static string NormalizeCode(string code, ConstituencyType type)
    {
        var trimmed = code.Trim();
        var prefix = type + "-";
        return trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? prefix + trimmed[prefix.Length..]
            : trimmed;
    }

    /// <summary>The number after the dash, used for natural sorting (NA-2 before NA-10).</summary>
    internal static int CodeNumber(string code)
    {
        var dash = code.IndexOf('-');
        return dash >= 0 && int.TryParse(code[(dash + 1)..], out var number) ? number : int.MaxValue;
    }

    private async Task<OperationResult> SaveAsync(string successMessage, string duplicateMessage, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok(successMessage);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail(duplicateMessage);
        }
    }

    private async Task<OperationResult> DeleteAsync(string successMessage, string inUseMessage, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok(successMessage);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail(inUseMessage);
        }
    }
}
