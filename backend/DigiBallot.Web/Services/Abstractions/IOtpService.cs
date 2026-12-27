using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Issues and verifies 6-digit email OTPs (F-28 to F-31, decision D8).</summary>
public interface IOtpService
{
    /// <summary>Cancels any open code, creates a new one, stores only its HMAC hash and emails it.</summary>
    Task<OperationResult> IssueAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>Checks a code: correct, unused, not expired, within the attempt limit. Marks the email verified on success.</summary>
    Task<OperationResult> VerifyAsync(int userId, string code, CancellationToken cancellationToken = default);

    /// <summary>Same rules as <see cref="IssueAsync"/>, but the email says the code is for resetting a forgotten password.</summary>
    Task<OperationResult> IssuePasswordResetAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>Checks a password-reset code with the same rules and marks it used. It does not touch the email-verified flag.</summary>
    Task<OperationResult> VerifyPasswordResetAsync(int userId, string code, CancellationToken cancellationToken = default);
}
