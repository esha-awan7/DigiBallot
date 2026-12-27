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
/// Module M5: elections (F-40) and eligibility (F-45).
/// Status changes are manual and one-way (D4). Editing is allowed only while Upcoming (D5).
/// Eligibility: all Approved voters are added when an election is created (D3).
/// </summary>
public sealed class ElectionService(DigiBallotDbContext db) : IElectionService
{
    public Task<List<ElectionListItem>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Project(db.Elections.AsNoTracking().OrderByDescending(e => e.StartDate))
            .ToListAsync(cancellationToken);

    public async Task<ElectionDetailsViewModel?> GetDetailsAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var item = await Project(db.Elections.AsNoTracking().Where(e => e.ElectionId == electionId))
            .FirstOrDefaultAsync(cancellationToken);
        if (item is null)
        {
            return null;
        }

        var counts = await db.Candidates.AsNoTracking()
            .Where(c => c.ElectionId == electionId)
            .Select(c => new { c.ScrutinyStatus, c.ConstituencyId })
            .ToListAsync(cancellationToken);

        return new ElectionDetailsViewModel
        {
            Election = item,
            RequiredType = Election.RequiredTypeFor(item.Type),
            PendingCandidateCount = counts.Count(c => c.ScrutinyStatus == ReviewStatus.Pending),
            RejectedCandidateCount = counts.Count(c => c.ScrutinyStatus == ReviewStatus.Rejected),
            ConstituenciesContested = counts.Where(c => c.ScrutinyStatus == ReviewStatus.Approved).Select(c => c.ConstituencyId).Distinct().Count()
        };
    }

    public Task<ElectionFormViewModel?> GetForEditAsync(int electionId, CancellationToken cancellationToken = default) =>
        db.Elections.AsNoTracking()
            .Where(e => e.ElectionId == electionId)
            .Select(e => new ElectionFormViewModel
            {
                ElectionId = e.ElectionId,
                Title = e.Title,
                Type = e.Type,
                StartDate = e.StartDate,
                EndDate = e.EndDate
            })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<OperationResult<int>> CreateAsync(ElectionFormViewModel model, CancellationToken cancellationToken = default)
    {
        var election = new Election
        {
            Title = model.Title.Trim(),
            Type = model.Type!.Value,
            StartDate = TrimSeconds(model.StartDate!.Value),
            EndDate = TrimSeconds(model.EndDate!.Value)
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        db.Elections.Add(election);
        await db.SaveChangesAsync(cancellationToken);

        var added = await AddAllApprovedAsync(election.ElectionId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return OperationResult<int>.Ok(election.ElectionId,
            $"Election '{election.Title}' created. {added} approved voter(s) were made eligible.");
    }

    public async Task<OperationResult> UpdateAsync(ElectionFormViewModel model, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.FirstOrDefaultAsync(e => e.ElectionId == model.ElectionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        if (!election.IsEditable)
        {
            return OperationResult.Fail("An election can be edited only while it is Upcoming.");
        }

        if (election.Type != model.Type!.Value &&
            await db.Candidates.AnyAsync(c => c.ElectionId == election.ElectionId, cancellationToken))
        {
            return OperationResult.Fail("The type cannot change while the election has candidates (their constituency type depends on it). Remove the candidates first.");
        }

        election.Title = model.Title.Trim();
        election.Type = model.Type.Value;
        election.StartDate = TrimSeconds(model.StartDate!.Value);
        election.EndDate = TrimSeconds(model.EndDate!.Value);

        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok($"Election '{election.Title}' updated.");
    }

    public async Task<OperationResult> DeleteAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        if (!election.IsEditable)
        {
            return OperationResult.Fail("Only an Upcoming election can be deleted. Active and Closed elections are kept for the record.");
        }

        db.Elections.Remove(election);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok($"Election '{election.Title}' deleted.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail("This election still has candidates. Delete its candidates first.");
        }
    }

    public async Task<OperationResult> OpenAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        if (!await db.Candidates.AnyAsync(c => c.ElectionId == electionId && c.ScrutinyStatus == ReviewStatus.Approved, cancellationToken))
        {
            return OperationResult.Fail("Approve at least one candidate before opening the election.");
        }

        return await ChangeStatusAsync(election, e => e.Open(), "opened. Voting has started", cancellationToken);
    }

    public async Task<OperationResult> CloseAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        return await ChangeStatusAsync(election, e => e.Close(), "closed. Results are now available", cancellationToken);
    }

    public async Task<EligibilityViewModel?> GetEligibilityAsync(int electionId, string? search, int page, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return null;
        }

        var requiredType = election.RequiredConstituencyType;
        var query = db.VoterEligibility.AsNoTracking().Where(ve => ve.ElectionId == electionId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(ve =>
                ve.Voter.User.FullName.Contains(term) ||
                ve.Voter.User.Email.Contains(term) ||
                ve.Voter.SampleCnic.Contains(term));
        }

        var projected = query
            .OrderBy(ve => ve.VoterId)
            .Select(ve => new EligibleVoterItem(
                ve.VoterId,
                ve.Voter.User.FullName,
                ve.Voter.SampleCnic,
                ve.Voter.Constituencies
                    .Where(vc => vc.ConstituencyType == requiredType)
                    .Select(vc => vc.Constituency.Code)
                    .FirstOrDefault(),
                db.VoterParticipation.Any(p => p.VoterId == ve.VoterId && p.ElectionId == electionId)));

        return new EligibilityViewModel
        {
            ElectionId = election.ElectionId,
            Title = election.Title,
            Status = election.Status,
            Search = search,
            Voters = await PagedList<EligibleVoterItem>.CreateAsync(projected, page, PagedList<EligibleVoterItem>.DefaultPageSize, cancellationToken),
            ApprovedNotEligibleCount = await db.Voters.CountAsync(v =>
                v.ApprovalStatus == ReviewStatus.Approved &&
                !v.Eligibilities.Any(x => x.ElectionId == electionId), cancellationToken)
        };
    }

    public async Task<OperationResult> AssignAllApprovedAsync(int electionId, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        if (election.Status == ElectionStatus.Closed)
        {
            return OperationResult.Fail("Eligibility cannot change after the election is closed.");
        }

        var added = await AddAllApprovedAsync(electionId, cancellationToken);
        return OperationResult.Ok(added == 0
            ? "Every approved voter is already eligible."
            : $"{added} approved voter(s) were made eligible.");
    }

    public async Task<OperationResult> AddEligibilityAsync(int electionId, string sampleCnic, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        if (election.Status == ElectionStatus.Closed)
        {
            return OperationResult.Fail("Eligibility cannot change after the election is closed.");
        }

        var cnic = (sampleCnic ?? string.Empty).Trim();
        var voter = await db.Voters.Include(v => v.User).FirstOrDefaultAsync(v => v.SampleCnic == cnic, cancellationToken);
        if (voter is null)
        {
            return OperationResult.Fail($"No voter has the sample CNIC {cnic}.");
        }

        if (!voter.IsApproved)
        {
            return OperationResult.Fail($"{voter.User.FullName} is not approved, so they cannot be made eligible.");
        }

        if (await db.VoterEligibility.AnyAsync(ve => ve.VoterId == voter.VoterId && ve.ElectionId == electionId, cancellationToken))
        {
            return OperationResult.Fail($"{voter.User.FullName} is already eligible for this election.");
        }

        db.VoterEligibility.Add(new VoterEligibility { VoterId = voter.VoterId, ElectionId = electionId });
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok($"{voter.User.FullName} is now eligible for this election.");
    }

    public async Task<OperationResult> RemoveEligibilityAsync(int electionId, int voterId, CancellationToken cancellationToken = default)
    {
        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null)
        {
            return OperationResult.Fail("The election was not found.");
        }

        if (election.Status == ElectionStatus.Closed)
        {
            return OperationResult.Fail("Eligibility cannot change after the election is closed.");
        }

        if (await db.VoterParticipation.AnyAsync(p => p.VoterId == voterId && p.ElectionId == electionId, cancellationToken))
        {
            return OperationResult.Fail("This voter has already voted in this election, so their eligibility cannot be removed.");
        }

        var row = await db.VoterEligibility.FirstOrDefaultAsync(ve => ve.VoterId == voterId && ve.ElectionId == electionId, cancellationToken);
        if (row is null)
        {
            return OperationResult.Fail("This voter is not eligible for this election.");
        }

        db.VoterEligibility.Remove(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok("Eligibility removed.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail("This voter has already voted in this election, so their eligibility cannot be removed.");
        }
    }

    public async Task<List<LookupItem>> GetLookupAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.Elections.AsNoTracking()
            .OrderByDescending(e => e.StartDate)
            .Select(e => new { e.ElectionId, e.Title, e.Status })
            .ToListAsync(cancellationToken);

        return rows.Select(e => new LookupItem(e.ElectionId, $"{e.Title} ({e.Status})", e.Status.ToString())).ToList();
    }

    /* ------------------------------------------------------------------ Helpers */

    private IQueryable<ElectionListItem> Project(IQueryable<Election> elections) =>
        elections.Select(e => new ElectionListItem(
            e.ElectionId,
            e.Title,
            e.Type,
            e.StartDate,
            e.EndDate,
            e.Status,
            e.Candidates.Count(),
            e.Candidates.Count(c => c.ScrutinyStatus == ReviewStatus.Approved),
            e.Eligibilities.Count(),
            db.VoterParticipation.Count(p => p.ElectionId == e.ElectionId)));

    /// <summary>Set-based insert so that 50,000 voters are handled in one statement.</summary>
    private Task<int> AddAllApprovedAsync(int electionId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO dbo.VoterEligibility (VoterId, ElectionId)
             SELECT v.VoterId, {electionId}
             FROM dbo.Voters v
             JOIN dbo.Users u ON u.UserId = v.UserId
             WHERE v.ApprovalStatus = N'Approved'
               AND u.IsEmailVerified = 1
               AND NOT EXISTS (SELECT 1 FROM dbo.VoterEligibility ve
                               WHERE ve.VoterId = v.VoterId AND ve.ElectionId = {electionId});
             """,
            cancellationToken);

    private async Task<OperationResult> ChangeStatusAsync(Election election, Action<Election> change, string verb, CancellationToken cancellationToken)
    {
        try
        {
            change(election);
        }
        catch (DomainRuleException ex)
        {
            return OperationResult.Fail(ex.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok($"Election '{election.Title}' {verb}.");
    }

    private static DateTime TrimSeconds(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, DateTimeKind.Unspecified);
}
