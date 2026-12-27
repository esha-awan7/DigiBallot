using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M8 (part 2): the paged, filterable audit log (F-22).</summary>
public interface IAuditLogService
{
    Task<AuditLogIndexViewModel> GetPageAsync(string? tableName, AuditAction? action, int page, CancellationToken cancellationToken = default);
}
