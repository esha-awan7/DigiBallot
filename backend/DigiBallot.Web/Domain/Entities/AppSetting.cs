namespace DigiBallot.Web.Domain.Entities;

/// <summary>One administrator-controlled setting stored as a key and a value. Table: AppSettings.</summary>
public class AppSetting
{
    /// <summary>Setting key: "ApprovalMode" or "ApprovalDelayMinutes".</summary>
    public string SettingKey { get; set; } = string.Empty;

    public string SettingValue { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; }
}
