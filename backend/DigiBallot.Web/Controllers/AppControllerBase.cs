using DigiBallot.Web.Models.Common;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Controllers;

/// <summary>
/// Base for every controller: helpers for the one-time messages shown by the _Alerts partial.
/// AdminControllerBase and VoterControllerBase inherit from it and add the area and role rules.
/// </summary>
public abstract class AppControllerBase : Controller
{
    protected void Success(string message) => TempData[TempDataKeys.Success] = message;

    protected void Error(string message) => TempData[TempDataKeys.Error] = message;

    protected void Info(string message) => TempData[TempDataKeys.Info] = message;

    /// <summary>Shows the result's message as a success or an error.</summary>
    protected void Flash(OperationResult result)
    {
        if (string.IsNullOrWhiteSpace(result.Message))
        {
            return;
        }

        if (result.Succeeded)
        {
            Success(result.Message);
        }
        else
        {
            Error(result.Message);
        }
    }

    /// <summary>Adds a service failure to the form so it is shown in the validation summary.</summary>
    protected void AddFormError(OperationResult result) => ModelState.AddModelError(string.Empty, result.Message);
}
