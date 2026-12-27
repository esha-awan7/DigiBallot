using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>
/// Module M6: voting (F-47 to F-51).
/// The service checks the rules first only to show friendly pages; the real enforcement is
/// sp_CastVote in the database, which re-checks every rule inside one transaction.
/// </summary>
public sealed class VotingService(DigiBallotDbContext db) : IVotingService
{
    /// <summary>Error numbers raised by sp_CastVote and the Ballots trigger, mapped to plain messages (F-51).</summary>
    private static readonly IReadOnlyDictionary<int, string> VoteErrors = new Dictionary<int, string>
    {
        [50001] = "Your registration is not approved or your email is not verified, so you cannot vote yet.",
        [50002] = "This election is not active, so votes are not being accepted.",
        [50003] = "You are not eligible to vote in this election.",
        [50004] = "That candidate does not belong to this election.",
        [50005] = "That candidate has not been approved, so you cannot vote for them.",
        [50006] = "That candidate is not standing in your constituency.",
        [50007] = "You have already voted in this election. Each voter can vote only once.",
        [50010] = "Votes are accepted only while the election is Active."
    };

    public async Task<VotingIndexViewModel> GetMyElectionsAsync(int voterId, CancellationToken cancellationToken = default)
    {
        var voter = await LoadVoterAsync(voterId, cancellationToken);
        if (voter is null)
        {
            return new VotingIndexViewModel { CanVote = false, BlockReason = "Your voter profile could not be found." };
        }

        var model = new VotingIndexViewModel
        {
            CanVote = voter.IsApproved && voter.User.IsEmailVerified,
            BlockReason = BlockReason(voter)
        };

        var elections = await db.VoterEligibility.AsNoTracking()
            .Where(ve => ve.VoterId == voterId && ve.Election.Status == ElectionStatus.Active)
            .OrderBy(ve => ve.Election.EndDate)
            .Select(ve => new
            {
                ve.Election.ElectionId,
                ve.Election.Title,
                ElectionType = ve.Election.Type,
                ve.Election.StartDate,
                ve.Election.EndDate,
                HasVoted = db.VoterParticipation.Any(p => p.VoterId == voterId && p.ElectionId == ve.ElectionId)
            })
            .ToListAsync(cancellationToken);

        var electionIds = elections.Select(e => e.ElectionId).ToList();
        var candidateCounts = await db.Candidates.AsNoTracking()
            .Where(c => electionIds.Contains(c.ElectionId) && c.ScrutinyStatus == ReviewStatus.Approved)
            .GroupBy(c => new { c.ElectionId, c.ConstituencyId })
            .Select(g => new { g.Key.ElectionId, g.Key.ConstituencyId, Count = g.Count() })
            .ToListAsync(cancellationToken);

        foreach (var e in elections)
        {
            var slot = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == Election.RequiredTypeFor(e.ElectionType));
            var count = slot is null
                ? 0
                : candidateCounts.Where(c => c.ElectionId == e.ElectionId && c.ConstituencyId == slot.ConstituencyId).Sum(c => c.Count);

            model.Elections.Add(new MyElectionItem(e.ElectionId, e.Title, e.ElectionType, e.StartDate, e.EndDate,
                slot?.Constituency.Code, count, e.HasVoted));
        }

        return model;
    }

    public async Task<OperationResult<BallotViewModel>> GetBallotAsync(int voterId, int electionId, CancellationToken cancellationToken = default)
    {
        var voter = await LoadVoterAsync(voterId, cancellationToken);
        if (voter is null)
        {
            return OperationResult<BallotViewModel>.Fail("Your voter profile could not be found.");
        }

        var blocked = BlockReason(voter);
        if (blocked is not null)
        {
            return OperationResult<BallotViewModel>.Fail(blocked);
        }

        var election = await db.Elections.AsNoTracking().FirstOrDefaultAsync(e => e.ElectionId == electionId, cancellationToken);
        if (election is null || election.Status != ElectionStatus.Active)
        {
            return OperationResult<BallotViewModel>.Fail(VoteErrors[50002]);
        }

        if (!await db.VoterEligibility.AnyAsync(ve => ve.VoterId == voterId && ve.ElectionId == electionId, cancellationToken))
        {
            return OperationResult<BallotViewModel>.Fail(VoteErrors[50003]);
        }

        if (await db.VoterParticipation.AnyAsync(p => p.VoterId == voterId && p.ElectionId == electionId, cancellationToken))
        {
            return OperationResult<BallotViewModel>.Fail(VoteErrors[50007]);
        }

        var slot = voter.Constituencies.FirstOrDefault(c => c.ConstituencyType == election.RequiredConstituencyType);
        if (slot is null)
        {
            return OperationResult<BallotViewModel>.Fail($"You have no {election.RequiredConstituencyType} constituency on record. Please contact the administrator.");
        }

        var candidates = await db.Candidates.AsNoTracking()
            .Where(c => c.ElectionId == electionId
                        && c.ConstituencyId == slot.ConstituencyId
                        && c.ScrutinyStatus == ReviewStatus.Approved)
            .OrderBy(c => c.Party == null)
            .ThenBy(c => c.Party!.PartyName)
            .ThenBy(c => c.FullName)
            .Select(c => new BallotCandidate(
                c.CandidateId,
                c.FullName,
                c.Party != null ? c.Party.PartyName : "Independent",
                c.Party != null ? c.Party.Symbol : null,
                c.PartyId == null))
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return OperationResult<BallotViewModel>.Fail("There are no approved candidates in your constituency for this election yet.");
        }

        return OperationResult<BallotViewModel>.Ok(new BallotViewModel
        {
            ElectionId = election.ElectionId,
            ElectionTitle = election.Title,
            ElectionType = election.Type,
            ConstituencyCode = slot.Constituency.Code,
            CityName = slot.Constituency.City.CityName,
            Candidates = candidates
        });
    }

    public async Task<OperationResult<ConfirmVoteViewModel>> GetConfirmationAsync(int voterId, int electionId, int candidateId, CancellationToken cancellationToken = default)
    {
        var ballot = await GetBallotAsync(voterId, electionId, cancellationToken);
        if (!ballot.Succeeded)
        {
            return OperationResult<ConfirmVoteViewModel>.Fail(ballot.Message);
        }

        var paper = ballot.Value!;
        var candidate = paper.Candidates.FirstOrDefault(c => c.CandidateId == candidateId);
        if (candidate is null)
        {
            return OperationResult<ConfirmVoteViewModel>.Fail("Please choose one candidate from your ballot.");
        }

        return OperationResult<ConfirmVoteViewModel>.Ok(new ConfirmVoteViewModel
        {
            ElectionId = electionId,
            CandidateId = candidateId,
            ElectionTitle = paper.ElectionTitle,
            ConstituencyCode = paper.ConstituencyCode,
            CandidateName = candidate.FullName,
            PartyName = candidate.PartyName,
            Symbol = candidate.Symbol
        });
    }

    public async Task<OperationResult> CastVoteAsync(int voterId, int electionId, int candidateId, CancellationToken cancellationToken = default)
    {
        try
        {
            await db.Database.ExecuteSqlAsync(
                $"EXEC dbo.sp_CastVote @VoterId = {voterId}, @ElectionId = {electionId}, @CandidateId = {candidateId};",
                cancellationToken);

            return OperationResult.Ok("Your vote has been recorded. Thank you for voting! Your choice is stored without your identity.");
        }
        catch (Exception ex) when (SqlErrors.Number(ex) is int number && VoteErrors.ContainsKey(number))
        {
            return OperationResult.Fail(VoteErrors[SqlErrors.Number(ex)!.Value]);
        }
    }

    /* ------------------------------------------------------------------ Helpers */

    private Task<Voter?> LoadVoterAsync(int voterId, CancellationToken cancellationToken) =>
        db.Voters.AsNoTracking()
            .Include(v => v.User)
            .Include(v => v.Constituencies).ThenInclude(vc => vc.Constituency).ThenInclude(c => c.City)
            .FirstOrDefaultAsync(v => v.VoterId == voterId, cancellationToken);

    private static string? BlockReason(Voter voter)
    {
        if (!voter.User.IsEmailVerified)
        {
            return "Please verify your email address before voting.";
        }

        return voter.ApprovalStatus switch
        {
            ReviewStatus.Pending => "Your registration is waiting for admin approval. You can vote once it is approved.",
            ReviewStatus.Rejected => "Your registration was rejected by the administrator, so you cannot vote.",
            _ => null
        };
    }
}
