namespace DigiBallot.Web.Models.Common;

/// <summary>
/// System timestamps are stored in UTC and shown in Pakistan Standard Time (UTC+5, no daylight saving).
/// Election start and end dates are already Pakistan wall-clock time and are shown as entered.
/// </summary>
public static class DisplayTime
{
    private static readonly TimeSpan PakistanOffset = TimeSpan.FromHours(5);

    public static string FromUtc(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(PakistanOffset).ToString("dd MMM yyyy, HH:mm") + " PKT";

    public static string Local(DateTime pakistanWallClock) =>
        pakistanWallClock.ToString("dd MMM yyyy, HH:mm");

    public static string LocalDate(DateTime pakistanWallClock) =>
        pakistanWallClock.ToString("dd MMM yyyy");
}
