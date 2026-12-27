using System.Security.Claims;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;

namespace DigiBallot.Web.Services.Abstractions;

/// <summary>Module M1: registration, login and the signed-in identity.</summary>
public interface IAccountService
{
    /// <summary>Creates the user, the Pending voter profile and both constituency slots, then sends the OTP.</summary>
    Task<OperationResult<ClaimsPrincipal>> RegisterVoterAsync(RegisterViewModel model, CancellationToken cancellationToken = default);

    /// <summary>Checks the email and password and builds the cookie identity.</summary>
    Task<OperationResult<ClaimsPrincipal>> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    /// <summary>Sends a fresh OTP to a voter whose email is not yet verified (the old code is cancelled).</summary>
    Task<OperationResult> ResendOtpAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Forgot password, step 1: emails a reset code to a voter account. The answer is always the same, so nobody
    /// can use this form to find out which emails are registered.
    /// </summary>
    Task<OperationResult> RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Forgot password, step 2: checks the code and saves the new password (stored only as a hash).</summary>
    Task<OperationResult> ResetPasswordAsync(string email, string code, string newPassword, CancellationToken cancellationToken = default);

    Task<bool> IsEmailVerifiedAsync(int userId, CancellationToken cancellationToken = default);

    Task<string?> GetEmailAsync(int userId, CancellationToken cancellationToken = default);
}
