namespace DigiBallot.Web.Domain.Enums;

/// <summary>
/// What happens to a voter after the email OTP is verified. Chosen by the administrator on the Settings page.
/// </summary>
public enum ApprovalMode
{
    /// <summary>The voter stays Pending until an administrator approves them (the original behaviour).</summary>
    Manual = 0,

    /// <summary>The voter is approved the moment the email is verified.</summary>
    Instant = 1,

    /// <summary>The voter is approved automatically after a delay, so the administrator can still reject them first.</summary>
    Delayed = 2
}
