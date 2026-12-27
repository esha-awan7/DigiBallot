using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>Module M4 (part 1): political parties (F-39).</summary>
public sealed class PartyService(DigiBallotDbContext db) : IPartyService
{
    public Task<List<PartyListItem>> GetAllAsync(CancellationToken cancellationToken = default) =>
        db.PoliticalParties.AsNoTracking()
            .OrderBy(p => p.PartyName)
            .Select(p => new PartyListItem(p.PartyId, p.PartyName, p.Symbol, p.Candidates.Count()))
            .ToListAsync(cancellationToken);

    public Task<PartyFormViewModel?> GetAsync(int partyId, CancellationToken cancellationToken = default) =>
        db.PoliticalParties.AsNoTracking()
            .Where(p => p.PartyId == partyId)
            .Select(p => new PartyFormViewModel { PartyId = p.PartyId, PartyName = p.PartyName, Symbol = p.Symbol })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<OperationResult> SaveAsync(PartyFormViewModel model, CancellationToken cancellationToken = default)
    {
        var name = model.PartyName.Trim();
        var symbol = model.Symbol.Trim();
        const string duplicate = "Another party already uses this name.";

        if (string.Equals(name, "Independent", StringComparison.OrdinalIgnoreCase))
        {
            return OperationResult.Fail("\"Independent\" is reserved for candidates without a party.");
        }

        if (await db.PoliticalParties.AnyAsync(p => p.PartyId != model.PartyId && p.PartyName == name, cancellationToken))
        {
            return OperationResult.Fail(duplicate);
        }

        PoliticalParty? party;
        if (model.IsEdit)
        {
            party = await db.PoliticalParties.FirstOrDefaultAsync(p => p.PartyId == model.PartyId, cancellationToken);
            if (party is null)
            {
                return OperationResult.Fail("The party was not found.");
            }
        }
        else
        {
            party = new PoliticalParty();
            db.PoliticalParties.Add(party);
        }

        party.PartyName = name;
        party.Symbol = symbol;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok($"Party '{name}' saved.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail(duplicate);
        }
    }

    public async Task<OperationResult> DeleteAsync(int partyId, CancellationToken cancellationToken = default)
    {
        var party = await db.PoliticalParties.FirstOrDefaultAsync(p => p.PartyId == partyId, cancellationToken);
        if (party is null)
        {
            return OperationResult.Fail("The party was not found.");
        }

        db.PoliticalParties.Remove(party);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok($"Party '{party.PartyName}' deleted.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail("This party has candidates, so it cannot be deleted.");
        }
    }

    public Task<List<LookupItem>> GetLookupAsync(CancellationToken cancellationToken = default) =>
        db.PoliticalParties.AsNoTracking()
            .OrderBy(p => p.PartyName)
            .Select(p => new LookupItem(p.PartyId, p.PartyName + " (" + p.Symbol + ")", null))
            .ToListAsync(cancellationToken);
}
