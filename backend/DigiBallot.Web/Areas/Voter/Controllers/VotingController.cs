using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Voter.Controllers;

/// <summary>
/// Module M6: eligible active elections, the ballot, confirmation and casting the vote (F-47 to F-51).
/// The voter id is read from the login cookie in every action and never from the form or the URL.
/// </summary>
public sealed class VotingController(IVotingService voting, ICurrentUser currentUser) : VoterControllerBase
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (currentUser.VoterId is not int voterId)
        {
            return Forbid();
        }

        return View(await voting.GetMyElectionsAsync(voterId, cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> Ballot(int id, CancellationToken cancellationToken)
    {
        if (currentUser.VoterId is not int voterId)
        {
            return Forbid();
        }

        var ballot = await voting.GetBallotAsync(voterId, id, cancellationToken);
        if (!ballot.Succeeded)
        {
            Error(ballot.Message);
            return RedirectToAction(nameof(Index));
        }

        return View(ballot.Value);
    }

    [HttpGet]
    public async Task<IActionResult> Confirm(int id, int? candidateId, CancellationToken cancellationToken)
    {
        if (currentUser.VoterId is not int voterId)
        {
            return Forbid();
        }

        if (candidateId is null)
        {
            Error("Please choose a candidate before continuing.");
            return RedirectToAction(nameof(Ballot), new { id });
        }

        var confirmation = await voting.GetConfirmationAsync(voterId, id, candidateId.Value, cancellationToken);
        if (!confirmation.Succeeded)
        {
            Error(confirmation.Message);
            return RedirectToAction(nameof(Index));
        }

        return View(confirmation.Value);
    }

    [HttpPost]
    public async Task<IActionResult> Cast(int electionId, int candidateId, CancellationToken cancellationToken)
    {
        if (currentUser.VoterId is not int voterId)
        {
            return Forbid();
        }

        var result = await voting.CastVoteAsync(voterId, electionId, candidateId, cancellationToken);
        Flash(result);
        return RedirectToAction(nameof(Index));
    }
}
