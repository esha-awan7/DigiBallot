using DigiBallot.Web.Data;
using DigiBallot.Web.Domain;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>
/// Module M4 (part 2): candidates and scrutiny (F-41, F-42).
/// Rules: changes only while the election is Upcoming (D5); constituency type must match the election (D6);
/// one candidate per party per seat; only Approved candidates reach the ballot.
/// </summary>
public sealed class CandidateService(DigiBallotDbContext db, ILocationService locations, IPartyService parties) : ICandidateService
{
    private const string LockedMessage = "Candidates can be added, edited, deleted or reviewed only while the election is Upcoming.";

    public async Task<CandidateIndexViewModel> GetIndexAsync(int? electionId, ReviewStatus? status, CancellationToken cancellationToken = default)
    {
        var elections = await db.Elections.AsNoTracking()
            .OrderByDescending(e => e.StartDate)
            .Select(e => new { e.ElectionId, e.Title, e.Status })
            .ToListAsync(cancellationToken);

        var model = new CandidateIndexViewModel
        {
            ElectionId = electionId,
            Status = status,
            Elections = elections.Select(e => new LookupItem(e.ElectionId, e.Title, e.Status.ToString())).ToList()
        };

        var query = db.Candidates.AsNoTracking();
        if (electionId.HasValue)
        {
            query = query.Where(c => c.ElectionId == electionId.Value);

            var selected = await db.Elections.AsNoTracking()
                .Where(e => e.ElectionId == electionId.Value)
                .Select(e => new { e.Title, e.Status })
                .FirstOrDefaultAsync(cancellationToken);

            model.SelectedElectionTitle = selected?.Title;
            model.SelectedElectionIsEditable = selected?.Status == ElectionStatus.Upcoming;
        }

        if (status.HasValue)
        {
            query = query.Where(c => c.ScrutinyStatus == status.Value);
        }

        var rows = await query
            .OrderByDescending(c => c.Election.StartDate)
            .ThenBy(c => c.Constituency.Code)
            .ThenBy(c => c.FullName)
            .Select(c => new CandidateListItem(
                c.CandidateId,
                c.FullName,
                c.Party != null ? c.Party.PartyName : "Independent",
                c.Party != null ? c.Party.Symbol : null,
                c.Constituency.Code,
                c.Constituency.City.CityName,
                c.ElectionId,
                c.Election.Title,
                c.Election.Status,
                c.ScrutinyStatus))
            .ToListAsync(cancellationToken);

        /* Keep elections grouped, but sort codes naturally inside each election. */
        model.Candidates = rows
            .GroupBy(r => r.ElectionId)
            .SelectMany(g => g.OrderBy(r => LocationService.CodeNumber(r.ConstituencyCode)).ThenBy(r => r.FullName))
            .ToList();

        return model;
    }

    public async Task<OperationResult<CandidateFormViewModel>> GetNewFormAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult<CandidateFormViewModel>.Fail("The election was not found.");
        }

        if (!election.IsEditable)
        {
            return OperationResult<CandidateFormViewModel>.Fail(LockedMessage);
        }

        var model = new CandidateFormViewModel { ElectionId = electionId };
        await FillOptionsAsync(model, cancellationToken);
        return OperationResult<CandidateFormViewModel>.Ok(model);
    }

    public async Task<CandidateFormViewModel?> GetForEditAsync(int candidateId, CancellationToken cancellationToken = default)
    {
        var model = await db.Candidates.AsNoTracking()
            .Where(c => c.CandidateId == candidateId)
            .Select(c => new CandidateFormViewModel
            {
                CandidateId = c.CandidateId,
                ElectionId = c.ElectionId,
                ConstituencyId = c.ConstituencyId,
                PartyId = c.PartyId,
                FullName = c.FullName
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (model is not null)
        {
            await FillOptionsAsync(model, cancellationToken);
        }

        return model;
    }

    public async Task FillOptionsAsync(CandidateFormViewModel model, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == model.ElectionId, cancellationToken);
        if (election is null)
        {
            return;
        }

        model.ElectionTitle = election.Title;
        model.RequiredType = election.RequiredConstituencyType;
        model.Constituencies = await locations.GetConstituencyLookupAsync(election.RequiredConstituencyType, null, cancellationToken);
        model.Parties = await parties.GetLookupAsync(cancellationToken);
    }

    public async Task<OperationResult> SaveAsync(CandidateFormViewModel model, CancellationToken cancellationToken = default)
    {
        Candidate? candidate = null;
        var electionId = model.ElectionId;

        if (model.IsEdit)
        {
            candidate = await db.Candidates.FirstOrDefaultAsync(c => c.CandidateId == model.CandidateId, cancellationToken);
            if (candidate is null)
            {
                return OperationResult.Fail("The candidate was not found.");
            }

            electionId = candidate.ElectionId;
        }

        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        if (!election.IsEditable)
        {
            return OperationResult.Fail(LockedMessage);
        }

        var constituencyId = model.ConstituencyId!.Value;
        var constituency = await db.Constituencies.AsNoTracking().FirstOrDefaultAsync(c => c.ConstituencyId == constituencyId, cancellationToken);
        if (constituency is null || constituency.Type != election.RequiredConstituencyType)
        {
            return OperationResult.Fail($"A {election.Type} election uses {election.RequiredConstituencyType} constituencies only.");
        }

        if (model.PartyId.HasValue && !await db.PoliticalParties.AnyAsync(p => p.PartyId == model.PartyId.Value, cancellationToken))
        {
            return OperationResult.Fail("Please select a valid party.");
        }

        var name = model.FullName.Trim();
        var candidateId = model.CandidateId;

        if (model.PartyId.HasValue && await db.Candidates.AnyAsync(c =>
                c.CandidateId != candidateId && c.ElectionId == electionId &&
                c.ConstituencyId == constituencyId && c.PartyId == model.PartyId.Value, cancellationToken))
        {
            return OperationResult.Fail("This party already has a candidate in this constituency for this election.");
        }

        if (await db.Candidates.AnyAsync(c =>
                c.CandidateId != candidateId && c.ElectionId == electionId &&
                c.ConstituencyId == constituencyId && c.FullName == name, cancellationToken))
        {
            return OperationResult.Fail("A candidate with this name already stands in this constituency.");
        }

        if (candidate is null)
        {
            candidate = new Candidate { ElectionId = electionId };
            db.Candidates.Add(candidate);
        }

        candidate.ConstituencyId = constituencyId;
        candidate.PartyId = model.PartyId;
        candidate.FullName = name;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok($"Candidate '{name}' saved. New candidates start as Pending until scrutiny.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail("This candidate clashes with an existing one (same name or same party in this seat).");
        }
    }

    public async Task<OperationResult> DeleteAsync(int candidateId, CancellationToken cancellationToken = default)
    {
        var candidate = await LoadEditableAsync(candidateId, cancellationToken);
        if (!candidate.Succeeded)
        {
            return candidate;
        }

        db.Candidates.Remove(candidate.Value!);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok($"Candidate '{candidate.Value!.FullName}' deleted.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail("This candidate has received votes and cannot be deleted.");
        }
    }

    public Task<OperationResult> ApproveAsync(int candidateId, CancellationToken cancellationToken = default) =>
        ReviewAsync(candidateId, approve: true, cancellationToken);

    public Task<OperationResult> RejectAsync(int candidateId, CancellationToken cancellationToken = default) =>
        ReviewAsync(candidateId, approve: false, cancellationToken);

    public Task<int?> GetElectionIdAsync(int candidateId, CancellationToken cancellationToken = default) =>
        db.Candidates.AsNoTracking()
            .Where(c => c.CandidateId == candidateId)
            .Select(c => (int?)c.ElectionId)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<OperationResult> ReviewAsync(int candidateId, bool approve, CancellationToken cancellationToken)
    {
        var loaded = await LoadEditableAsync(candidateId, cancellationToken);
        if (!loaded.Succeeded)
        {
            return loaded;
        }

        var candidate = loaded.Value!;
        try
        {
            if (approve)
            {
                candidate.Approve();
            }
            else
            {
                candidate.Reject();
            }
        }
        catch (DomainRuleException ex)
        {
            return OperationResult.Fail(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok($"Candidate '{candidate.FullName}' {(approve ? "approved" : "rejected")}.");
    }

    private async Task<OperationResult<Candidate>> LoadEditableAsync(int candidateId, CancellationToken cancellationToken)
    {
        var candidate = await db.Candidates
            .Include(c => c.Election)
            .FirstOrDefaultAsync(c => c.CandidateId == candidateId, cancellationToken);

        if (candidate is null)
        {
            return OperationResult<Candidate>.Fail("The candidate was not found.");
        }

        return candidate.Election.IsEditable
            ? OperationResult<Candidate>.Ok(candidate)
            : OperationResult<Candidate>.Fail(LockedMessage);
    }
}
