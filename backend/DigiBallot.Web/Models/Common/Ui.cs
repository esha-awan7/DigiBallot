using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Models.Common;

/// <summary>Small presentation helpers shared by the Razor views (badge colours and icons).</summary>
public static class Ui
{
    public static string Badge(ElectionStatus status) => status switch
    {
        ElectionStatus.Upcoming => "text-bg-info",
        ElectionStatus.Active => "text-bg-success",
        _ => "text-bg-secondary"
    };

    public static string Badge(ReviewStatus status) => status switch
    {
        ReviewStatus.Approved => "text-bg-success",
        ReviewStatus.Rejected => "text-bg-danger",
        _ => "text-bg-warning"
    };

    public static string Badge(AuditAction action) => action switch
    {
        AuditAction.Insert => "text-bg-success",
        AuditAction.Update => "text-bg-primary",
        _ => "text-bg-danger"
    };

    public static string Icon(ElectionStatus status) => status switch
    {
        ElectionStatus.Upcoming => "bi-hourglass-split",
        ElectionStatus.Active => "bi-broadcast",
        _ => "bi-lock"
    };

    public static string Icon(ElectionType type) => type == ElectionType.National ? "bi-bank" : "bi-building";

    /// <summary>First letters of a name for the round avatar on candidate cards.</summary>
    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant()
        };
    }
}
