namespace DigiBallot.Web.Domain.Enums;

/// <summary>Kind of change recorded by the audit triggers in AuditLogs.Action.</summary>
public enum AuditAction
{
    Insert,
    Update,
    Delete
}
