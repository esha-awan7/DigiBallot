using DigiBallot.Web.Domain.Enums;

namespace DigiBallot.Web.Domain.Entities;

/// <summary>A login account for an Admin or a Voter. Table: Users.</summary>
public class User
{
    /// <summary>Prefix of a password hash that can never match (sample and synthetic voters).</summary>
    public const string DisabledPasswordPrefix = "!";

    public int UserId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    /// <summary>Becomes true only through <see cref="MarkEmailVerified"/>.</summary>
    public bool IsEmailVerified { get; private set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>When the email OTP was verified (UTC). Empty for accounts verified before this column existed.</summary>
    public DateTime? EmailVerifiedAt { get; private set; }

    public Voter? Voter { get; set; }

    public ICollection<EmailOtp> EmailOtps { get; set; } = new List<EmailOtp>();

    /// <summary>True when this account has a usable password.</summary>
    public bool CanSignIn => !PasswordHash.StartsWith(DisabledPasswordPrefix, StringComparison.Ordinal);

    public void MarkEmailVerified(DateTime utcNow)
    {
        IsEmailVerified = true;
        EmailVerifiedAt ??= utcNow;
    }

    /// <summary>A new voter account; the email still has to be verified with an OTP.</summary>
    public static User NewVoter(string fullName, string email, DateTime utcNow) => new()
    {
        FullName = fullName,
        Email = email,
        Role = UserRole.Voter,
        IsEmailVerified = false,
        CreatedAt = utcNow
    };

    /// <summary>The seeded administrator; trusted, so already verified.</summary>
    public static User NewAdmin(string fullName, string email, DateTime utcNow) => new()
    {
        FullName = fullName,
        Email = email,
        Role = UserRole.Admin,
        IsEmailVerified = true,
        CreatedAt = utcNow
    };
}
