namespace DigiBallot.Web.Domain.Entities;

/// <summary>
/// One one-time password issued to a user. Only the HMAC hash is stored. Table: EmailOtps.
/// IsUsed = true always means "successfully used" (a cancelled code is expired instead, decision D8).
/// </summary>
public class EmailOtp
{
    public int OtpId { get; set; }

    public int UserId { get; set; }

    public string OtpHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; private set; }

    public bool IsUsed { get; private set; }

    public int AttemptCount { get; private set; }

    public User User { get; set; } = null!;

    public static EmailOtp Create(int userId, string otpHash, DateTime expiresAtUtc) => new()
    {
        UserId = userId,
        OtpHash = otpHash,
        ExpiresAt = expiresAtUtc,
        IsUsed = false,
        AttemptCount = 0
    };

    public bool IsExpired(DateTime utcNow) => utcNow >= ExpiresAt;

    /// <summary>Cancels an unused code by making it expire now.</summary>
    public void Cancel(DateTime utcNow)
    {
        if (!IsUsed && ExpiresAt > utcNow)
        {
            ExpiresAt = utcNow;
        }
    }

    /// <summary>Counts one wrong attempt.</summary>
    public void RegisterAttempt() => AttemptCount++;

    public void MarkUsed()
    {
        if (IsUsed)
        {
            throw new DomainRuleException("This code has already been used.");
        }

        IsUsed = true;
    }
}
