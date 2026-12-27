using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// One audit entry written by the triggers on Elections and Candidates. Table: AuditLogs.
/// The application only reads these rows (the app login has SELECT only).
/// </summary>
public class AuditLog
{
    public int LogId { get; set; }

    public string TableName { get; set; } = string.Empty;

    public AuditAction Action { get; set; }

    /// <summary>UserId taken from SESSION_CONTEXT; null if changed outside the app (for example in SSMS).</summary>
    public int? ChangedBy { get; set; }

    public DateTime ChangedAt { get; set; }

    /// <summary>JSON with the key and the old and new values.</summary>
    public string Details { get; set; } = string.Empty;

    public User? ChangedByUser { get; set; }
}
