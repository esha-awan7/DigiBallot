using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>Module M8 (part 2): the audit trail written by the triggers on Elections and Candidates (F-20 to F-22).</summary>
public sealed class AuditLogService(DigiBallotDbContext db) : IAuditLogService
{
    public static readonly IReadOnlyList<string> AuditedTables = ["Elections", "Candidates"];

    public async Task<AuditLogIndexViewModel> GetPageAsync(string? tableName, AuditAction? action, int page, CancellationToken cancellationToken = default)
    {
        var table = AuditedTables.FirstOrDefault(t => string.Equals(t, tableName, StringComparison.OrdinalIgnoreCase));
        var query = db.AuditLogs.AsNoTracking();

        if (table is not null)
        {
            query = query.Where(a => a.TableName == table);
        }

        if (action.HasValue)
        {
            query = query.Where(a => a.Action == action.Value);
        }

        var projected = query
            .OrderByDescending(a => a.ChangedAt)
            .ThenByDescending(a => a.LogId)
            .Select(a => new AuditLogItem(
                a.LogId,
                a.TableName,
                a.Action,
                a.ChangedByUser != null ? a.ChangedByUser.FullName : null,
                a.ChangedByUser != null ? a.ChangedByUser.Email : null,
                a.ChangedAt,
                a.Details));

        return new AuditLogIndexViewModel
        {
            TableName = table,
            Action = action,
            Logs = await PagedList<AuditLogItem>.CreateAsync(projected, page, 25, cancellationToken)
        };
    }
}
