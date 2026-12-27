namespace DigiBallot.Web.Models.Common;

/// <summary>An id and display name for a drop-down list. Group is optional (shown as an option group).</summary>
public sealed record LookupItem(int Id, string Name, string? Group = null);
