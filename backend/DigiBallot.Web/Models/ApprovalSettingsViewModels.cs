using System.ComponentModel.DataAnnotations;
using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Models;

/// <summary>The current voter-approval rule: the mode and (for Delayed) the number of minutes.</summary>
public sealed record ApprovalSettings(ApprovalMode Mode, int DelayMinutes)
{
    public const int MinDelayMinutes = 1;
    public const int MaxDelayMinutes = 60;
    public const int DefaultDelayMinutes = 2;

    /// <summary>Used when nothing is stored yet: the original behaviour (the administrator approves).</summary>
    public static ApprovalSettings Default { get; } = new(ApprovalMode.Manual, DefaultDelayMinutes);
}

/// <summary>The admin Settings page form.</summary>
public sealed class ApprovalSettingsViewModel
{
    public static readonly int[] DelayChoices = [1, 2, 5, 10];

    [Display(Name = "Approval mode")]
    public ApprovalMode Mode { get; set; } = ApprovalMode.Manual;

    [Display(Name = "Delay (minutes)")]
    [Range(ApprovalSettings.MinDelayMinutes, ApprovalSettings.MaxDelayMinutes, ErrorMessage = "The delay must be between 1 and 60 minutes.")]
    public int DelayMinutes { get; set; } = ApprovalSettings.DefaultDelayMinutes;
}
