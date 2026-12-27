using DigiBallot.Web.Controllers;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>
/// Inheritance: every Admin controller gets the area and the Admin-only rule from here,
/// so no admin page can be forgotten without protection.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public abstract class AdminControllerBase : AppControllerBase
{
}
