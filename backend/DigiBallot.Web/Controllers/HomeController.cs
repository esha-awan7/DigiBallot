using System.Diagnostics;
using DigiBallot.Web.Models;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Controllers;

/// <summary>Landing page (shown to everyone, signed in or not) and the global error page.</summary>
[AllowAnonymous]
public sealed class HomeController : AppControllerBase
{
    public IActionResult Index() => View();

    /// <summary>Handles unhandled exceptions (production) and status codes such as 404 (all environments).</summary>
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? code)
    {
        var model = new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            StatusCode = code ?? 500
        };

        switch (code)
        {
            case 404:
                model.Title = "Page not found";
                model.Message = "The page you asked for does not exist or was moved.";
                break;
            case 403:
                model.Title = "Access denied";
                model.Message = "You do not have permission to open this page.";
                break;
            case 400:
                model.Title = "Bad request";
                model.Message = "The request could not be processed. If you submitted a form, please reload the page and try again.";
                break;
        }

        Response.StatusCode = model.StatusCode;
        return View(model);
    }
}
