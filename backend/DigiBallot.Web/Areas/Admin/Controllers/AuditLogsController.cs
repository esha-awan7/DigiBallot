using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace DigiBallot.Web.Areas.Admin.Controllers;

/// <summary>Module M8: read-only audit log written by the database triggers (F-22).</summary>
public sealed class AuditLogsController(IAuditLogService auditLogs) : AdminControllerBase
{
    /// <remarks>The filter is called "auditAction" because "action" is a reserved MVC route value.</remarks>
    public async Task<IActionResult> Index(string? table, AuditAction? auditAction, int page = 1, CancellationToken cancellationToken = default) =>
        View(await auditLogs.GetPageAsync(table, auditAction, page, cancellationToken));
}
