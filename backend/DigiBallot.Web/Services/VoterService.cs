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

/// <summary>Module M3: voter review, editing and deletion (F-43, F-44), and the voter's own profile (F-50).</summary>
public sealed class VoterService(
    DigiBallotDbContext db,
    ILocationService locations,
    IApprovalSettingsService approvalSettings,
    TimeProvider clock) : IVoterService
{
    public async Task<VoterIndexViewModel> SearchAsync(string? search, ReviewStatus? status, int page, CancellationToken cancellationToken = default)
    {
        var query = db.Voters.AsNoTracking();

        if (status.HasValue)
        {
            query = query.Where(v => v.ApprovalStatus == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(v =>
                v.User.FullName.Contains(term) ||
                v.User.Email.Contains(term) ||
                v.SampleCnic.Contains(term));
        }

        var projected = query
            .OrderByDescending(v => v.VoterId)
            .Select(v => new VoterListItem(
                v.VoterId,
                v.User.FullName,
                v.User.Email,
                v.SampleCnic,
                v.ApprovalStatus,
                v.User.IsEmailVerified,
                v.Constituencies.Where(c => c.ConstituencyType == ConstituencyType.NA).Select(c => c.Constituency.Code).FirstOrDefault(),
                v.Constituencies.Where(c => c.ConstituencyType == ConstituencyType.PA).Select(c => c.Constituency.Code).FirstOrDefault(),
                v.User.EmailVerifiedAt));

        var counts = await db.Voters.AsNoTracking()
            .GroupBy(v => v.ApprovalStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return new VoterIndexViewModel
        {
            Voters = await PagedList<VoterListItem>.CreateAsync(projected, page, PagedList<VoterListItem>.DefaultPageSize, cancellationToken),
            Search = search,
            Status = status,
            PendingCount = counts.Where(c => c.Status == ReviewStatus.Pending).Sum(c => c.Count),
            ApprovedCount = counts.Where(c => c.Status == ReviewStatus.Approved).Sum(c => c.Count),
            RejectedCount = counts.Where(c => c.Status == ReviewStatus.Rejected).Sum(c => c.Count),
            Approval = await approvalSettings.GetAsync(cancellationToken)
        };
    }

    public async Task<VoterDetailsViewModel?> GetDetailsAsync(int voterId, CancellationToken cancellationToken = default)
    {
        var voter = await LoadVoterGraphAsync(voterId, cancellationToken);
        if (voter is null)
        {
            return null;
        }

        var na = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == ConstituencyType.NA)?.Constituency;
        var pa = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == ConstituencyType.PA)?.Constituency;

        return new VoterDetailsViewModel
        {
            VoterId = voter.VoterId,
            FullName = voter.User.FullName,
            Email = voter.User.Email,
            SampleCnic = voter.SampleCnic,
            UnionCouncil = voter.UnionCouncil,
            PollingStationNo = voter.PollingStationNo,
            ApprovalStatus = voter.ApprovalStatus,
            IsEmailVerified = voter.User.IsEmailVerified,
            CreatedAt = voter.User.CreatedAt,
            ProvinceName = (na ?? pa)?.City.Province.ProvinceName,
            NaCode = na?.Code,
            NaCity = na?.City.CityName,
            PaCode = pa?.Code,
            PaCity = pa?.City.CityName,
            Elections = await GetElectionStatusesAsync(voterId, cancellationToken)
        };
    }

    public async Task<VoterEditViewModel?> GetForEditAsync(int voterId, CancellationToken cancellationToken = default)
    {
        var voter = await LoadVoterGraphAsync(voterId, cancellationToken);
        if (voter is null)
        {
            return null;
        }

        var model = new VoterEditViewModel
        {
            VoterId = voter.VoterId,
            UnionCouncil = voter.UnionCouncil,
            PollingStationNo = voter.PollingStationNo,
            NaConstituencyId = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == ConstituencyType.NA)?.ConstituencyId,
            PaConstituencyId = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == ConstituencyType.PA)?.ConstituencyId
        };

        await FillOptionsAsync(model, cancellationToken);
        return model;
    }

    public async Task FillOptionsAsync(VoterEditViewModel model, CancellationToken cancellationToken = default)
    {
        var header = await db.Voters.AsNoTracking()
            .Where(v => v.VoterId == model.VoterId)
            .Select(v => new { v.User.FullName, v.User.Email, v.SampleCnic })
            .FirstOrDefaultAsync(cancellationToken);

        if (header is not null)
        {
            model.FullName = header.FullName;
            model.Email = header.Email;
            model.SampleCnic = header.SampleCnic;
        }

        model.NaOptions = await locations.GetConstituencyLookupAsync(ConstituencyType.NA, null, cancellationToken);
        model.PaOptions = await locations.GetConstituencyLookupAsync(ConstituencyType.PA, null, cancellationToken);
    }

    public async Task<OperationResult> UpdateAsync(VoterEditViewModel model, CancellationToken cancellationToken = default)
    {
        var voter = await db.Voters
            .Include(v => v.Constituencies)
            .FirstOrDefaultAsync(v => v.VoterId == model.VoterId, cancellationToken);
        if (voter is null)
        {
            return OperationResult.Fail("The voter was not found.");
        }

        var na = await db.Constituencies.AsNoTracking().Include(c => c.City)
            .FirstOrDefaultAsync(c => c.ConstituencyId == model.NaConstituencyId, cancellationToken);
        var pa = await db.Constituencies.AsNoTracking().Include(c => c.City)
            .FirstOrDefaultAsync(c => c.ConstituencyId == model.PaConstituencyId, cancellationToken);

        if (na is null || na.Type != ConstituencyType.NA || pa is null || pa.Type != ConstituencyType.PA)
        {
            return OperationResult.Fail("Please select one NA and one PA constituency.");
        }

        if (na.City.ProvinceId != pa.City.ProvinceId)
        {
            return OperationResult.Fail("The NA and PA constituencies must be in the same province.");
        }

        voter.UnionCouncil = model.UnionCouncil.Trim();
        voter.PollingStationNo = model.PollingStationNo.Trim();
        SetSlot(voter, ConstituencyType.NA, na.ConstituencyId);
        SetSlot(voter, ConstituencyType.PA, pa.ConstituencyId);

        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok("Voter details updated.");
    }

    public async Task<OperationResult> ApproveAsync(int voterId, CancellationToken cancellationToken = default)
    {
        var voter = await db.Voters.Include(v => v.User).FirstOrDefaultAsync(v => v.VoterId == voterId, cancellationToken);
        if (voter is null)
        {
            return OperationResult.Fail("The voter was not found.");
        }

        if (!voter.User.IsEmailVerified)
        {
            return OperationResult.Fail($"{voter.User.FullName} has not verified their email yet. A voter can be approved only after email verification.");
        }

        return await ApproveVoterAsync(voter, cancellationToken);
    }

    public async Task<OperationResult> ApplyApprovalPolicyAfterVerificationAsync(int userId, CancellationToken cancellationToken = default)
    {
        const string ManualMessage = "Your email is verified. An administrator will now review your registration.";

        var settings = await approvalSettings.GetAsync(cancellationToken);
        if (settings.Mode == ApprovalMode.Manual)
        {
            return OperationResult.Ok(ManualMessage);
        }

        if (settings.Mode == ApprovalMode.Delayed)
        {
            return OperationResult.Ok($"Your email is verified. You will be approved automatically in about {settings.DelayMinutes} minute(s).");
        }

        var voter = await db.Voters.Include(v => v.User).FirstOrDefaultAsync(v => v.UserId == userId, cancellationToken);
        if (voter is null || !voter.User.IsEmailVerified || voter.ApprovalStatus != ReviewStatus.Pending)
        {
            return OperationResult.Ok(ManualMessage);
        }

        try
        {
            var approved = await ApproveVoterAsync(voter, cancellationToken);
            return approved.Succeeded
                ? OperationResult.Ok("Your email is verified and your registration is approved. You can vote in any open election.")
                : OperationResult.Ok(ManualMessage);
        }
        catch (DbUpdateException)
        {
            /* The email is already verified; if the automatic approval fails, the administrator can still approve the voter. */
            db.ChangeTracker.Clear();
            return OperationResult.Ok(ManualMessage);
        }
    }

    public async Task<int> ApproveDueAsync(CancellationToken cancellationToken = default)
    {
        var settings = await approvalSettings.GetAsync(cancellationToken);
        if (settings.Mode != ApprovalMode.Delayed)
        {
            return 0;
        }

        /* Only voters whose verification time is known; voters verified before that column existed stay with the administrator. */
        var cutoff = clock.GetUtcNow().UtcDateTime.AddMinutes(-settings.DelayMinutes);
        var dueIds = await db.Voters.AsNoTracking()
            .Where(v => v.ApprovalStatus == ReviewStatus.Pending
                        && v.User.IsEmailVerified
                        && v.User.EmailVerifiedAt != null
                        && v.User.EmailVerifiedAt <= cutoff)
            .Select(v => v.VoterId)
            .ToListAsync(cancellationToken);

        var approvedCount = 0;
        foreach (var voterId in dueIds)
        {
            /* Reload each voter: the administrator may have rejected or approved them a moment ago. */
            var voter = await db.Voters.Include(v => v.User).FirstOrDefaultAsync(v => v.VoterId == voterId, cancellationToken);
            if (voter is null || voter.ApprovalStatus != ReviewStatus.Pending)
            {
                continue;
            }

            try
            {
                if ((await ApproveVoterAsync(voter, cancellationToken)).Succeeded)
                {
                    approvedCount++;
                }
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
            }
        }

        return approvedCount;
    }

    /// <summary>Marks the voter Approved and makes them eligible for every election that is not Closed (decision D3).</summary>
    private async Task<OperationResult> ApproveVoterAsync(Voter voter, CancellationToken cancellationToken)
    {
        try
        {
            voter.Approve();
        }
        catch (DomainRuleException ex)
        {
            return OperationResult.Fail(ex.Message);
        }

        var voterId = voter.VoterId;
        var electionIds = await db.Elections
            .Where(e => e.Status != ElectionStatus.Closed && !e.Eligibilities.Any(x => x.VoterId == voterId))
            .Select(e => e.ElectionId)
            .ToListAsync(cancellationToken);

        foreach (var electionId in electionIds)
        {
            db.VoterEligibility.Add(new VoterEligibility { VoterId = voterId, ElectionId = electionId });
        }

        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok($"{voter.User.FullName} approved and made eligible for {electionIds.Count} open or upcoming election(s).");
    }

    public async Task<OperationResult> RejectAsync(int voterId, CancellationToken cancellationToken = default)
    {
        var voter = await db.Voters.Include(v => v.User).FirstOrDefaultAsync(v => v.VoterId == voterId, cancellationToken);
        if (voter is null)
        {
            return OperationResult.Fail("The voter was not found.");
        }

        try
        {
            voter.Reject();
        }
        catch (DomainRuleException ex)
        {
            return OperationResult.Fail(ex.Message);
        }

        var removable = await db.VoterEligibility
            .Where(ve => ve.VoterId == voterId
                         && ve.Election.Status != ElectionStatus.Closed
                         && !db.VoterParticipation.Any(p => p.VoterId == voterId && p.ElectionId == ve.ElectionId))
            .ToListAsync(cancellationToken);

        db.VoterEligibility.RemoveRange(removable);
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult.Ok($"{voter.User.FullName} rejected. Removed from {removable.Count} open or upcoming election(s).");
    }

    public async Task<OperationResult> DeleteAsync(int voterId, CancellationToken cancellationToken = default)
    {
        var voter = await db.Voters.Include(v => v.User).FirstOrDefaultAsync(v => v.VoterId == voterId, cancellationToken);
        if (voter is null)
        {
            return OperationResult.Fail("The voter was not found.");
        }

        if (await db.VoterParticipation.AnyAsync(p => p.VoterId == voterId, cancellationToken))
        {
            return OperationResult.Fail("This voter has voted in an election, so the record is kept for turnout and cannot be deleted.");
        }

        var name = voter.User.FullName;
        db.Voters.Remove(voter);
        db.Users.Remove(voter.User);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return OperationResult.Ok($"Voter {name} deleted.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail("This voter is still referenced by other records and cannot be deleted.");
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return OperationResult.Fail("The voter could not be deleted. Reject the voter instead to remove them from upcoming elections.");
        }
    }

    public async Task<VoterProfileViewModel?> GetProfileAsync(int voterId, CancellationToken cancellationToken = default)
    {
        var voter = await LoadVoterGraphAsync(voterId, cancellationToken);
        if (voter is null)
        {
            return null;
        }

        var na = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == ConstituencyType.NA)?.Constituency;
        var pa = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == ConstituencyType.PA)?.Constituency;
        var elections = await GetElectionStatusesAsync(voterId, cancellationToken);

        return new VoterProfileViewModel
        {
            FullName = voter.User.FullName,
            Email = voter.User.Email,
            SampleCnic = voter.SampleCnic,
            UnionCouncil = voter.UnionCouncil,
            PollingStationNo = voter.PollingStationNo,
            ApprovalStatus = voter.ApprovalStatus,
            IsEmailVerified = voter.User.IsEmailVerified,
            CreatedAt = voter.User.CreatedAt,
            ProvinceName = (na ?? pa)?.City.Province.ProvinceName,
            NaCode = na?.Code,
            NaCity = na?.City.CityName,
            PaCode = pa?.Code,
            PaCity = pa?.City.CityName,
            Elections = elections,
            ActiveElectionsToVote = elections.Count(e => e.Status == ElectionStatus.Active && !e.HasVoted),
            AutoApproveInSeconds = await GetAutoApproveInSecondsAsync(voter, cancellationToken)
        };
    }

    /* ------------------------------------------------------------------ Helpers */

    /// <summary>Seconds until a Pending, verified voter is approved automatically; null when the Delayed mode does not apply.</summary>
    private async Task<int?> GetAutoApproveInSecondsAsync(Voter voter, CancellationToken cancellationToken)
    {
        if (voter.ApprovalStatus != ReviewStatus.Pending || !voter.User.IsEmailVerified || voter.User.EmailVerifiedAt is null)
        {
            return null;
        }

        var settings = await approvalSettings.GetAsync(cancellationToken);
        if (settings.Mode != ApprovalMode.Delayed)
        {
            return null;
        }

        var due = voter.User.EmailVerifiedAt.Value.AddMinutes(settings.DelayMinutes);
        var left = due - clock.GetUtcNow().UtcDateTime;
        return (int)Math.Max(0, Math.Ceiling(left.TotalSeconds));
    }

    private Task<Voter?> LoadVoterGraphAsync(int voterId, CancellationToken cancellationToken) =>
        db.Voters.AsNoTracking()
            .Include(v => v.User)
            .Include(v => v.Constituencies).ThenInclude(vc => vc.Constituency).ThenInclude(c => c.City).ThenInclude(c => c.Province)
            .AsSplitQuery()
            .FirstOrDefaultAsync(v => v.VoterId == voterId, cancellationToken);

    /// <summary>Elections the voter is eligible for, and only WHETHER they voted (never for whom).</summary>
    private Task<List<VoterElectionStatus>> GetElectionStatusesAsync(int voterId, CancellationToken cancellationToken) =>
        db.VoterEligibility.AsNoTracking()
            .Where(ve => ve.VoterId == voterId)
            .OrderByDescending(ve => ve.Election.StartDate)
            .Select(ve => new VoterElectionStatus(
                ve.ElectionId,
                ve.Election.Title,
                ve.Election.Type,
                ve.Election.Status,
                db.VoterParticipation.Any(p => p.VoterId == voterId && p.ElectionId == ve.ElectionId)))
            .ToListAsync(cancellationToken);

    private void SetSlot(Voter voter, ConstituencyType type, int constituencyId)
    {
        var slot = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == type);
        if (slot is null)
        {
            db.VoterConstituencies.Add(new VoterConstituency { VoterId = voter.VoterId, ConstituencyType = type, ConstituencyId = constituencyId });
        }
        else
        {
            slot.ConstituencyId = constituencyId;
        }
    }
}
