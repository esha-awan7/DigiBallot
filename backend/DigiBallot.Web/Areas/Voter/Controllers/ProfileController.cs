using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Voter.Controllers;

/// <summary>The voter's own dashboard: profile, constituencies, approval and voting status (F-50).</summary>
public sealed class ProfileController(IVoterService voters, ICurrentUser currentUser) : VoterControllerBase
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        /* The voter id always comes from the login cookie, so a voter can only ever see their own data (F-35). */
        var voterId = currentUser.VoterId;
        if (voterId is null)
        {
            return Forbid();
        }

        var model = await voters.GetProfileAsync(voterId.Value, cancellationToken);
        return model is null ? NotFound() : View(model);
    }
}
