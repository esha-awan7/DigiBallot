namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>Bound from the "Smtp" configuration section. Username and Password live in user-secrets.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string FromAddress { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}

/// <summary>Bound from the "Otp" configuration section. HmacKey lives in user-secrets.</summary>
public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    public string HmacKey { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 5;
    public int MaxAttempts { get; set; } = 5;
    public int Length { get; set; } = 6;
}

/// <summary>Bound from the "Seed" configuration section: the first administrator. All values live in user-secrets.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string AdminName { get; set; } = string.Empty;
    public string AdminEmail { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;
}
