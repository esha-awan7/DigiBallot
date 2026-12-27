using DigiBallot.Web.Controllers;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Voter.Controllers;

/// <summary>
/// Inheritance: every Voter-area controller gets the area and the Voter-only rule from here.
/// (This namespace is named after the area; the Voter entity is never used directly in this area.)
/// </summary>
[Area("Voter")]
[Authorize(Roles = AppRoles.Voter)]
public abstract class VoterControllerBase : AppControllerBase
{
}
