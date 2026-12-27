using System.Security.Cryptography;
using System.Text;
using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>
/// Email OTP rules (decision D8): random digits from a cryptographic RNG, 5-minute expiry, single use,
/// at most 5 wrong attempts, and a new code cancels the old one. Only HMAC-SHA256("UserId:code") is stored.
/// </summary>
public sealed class OtpService(
    DigiBallotDbContext db,
    IEmailSender emailSender,
    IOptions<OtpOptions> options,
    TimeProvider clock,
    ILogger<OtpService> logger) : IOtpService
{
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(30);

    public Task<OperationResult> IssueAsync(User user, CancellationToken cancellationToken = default) =>
        IssueCoreAsync(user, forPasswordReset: false, cancellationToken);

    public Task<OperationResult> IssuePasswordResetAsync(User user, CancellationToken cancellationToken = default) =>
        IssueCoreAsync(user, forPasswordReset: true, cancellationToken);

    private async Task<OperationResult> IssueCoreAsync(User user, bool forPasswordReset, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.HmacKey))
        {
            logger.LogError("Otp:HmacKey is not configured. Set it with dotnet user-secrets.");
            return OperationResult.Fail("Email verification is not configured on this server (missing OTP key). Please contact the administrator.");
        }

        var now = NowUtc();
        var expiry = TimeSpan.FromMinutes(Math.Clamp(settings.ExpiryMinutes, 1, 60));

        var openCodes = await db.EmailOtps
            .Where(o => o.UserId == user.UserId && !o.IsUsed && o.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        /* A code issued less than 30 seconds ago (its expiry is still almost the full lifetime away). */
        if (openCodes.Any(o => o.ExpiresAt - now > expiry - ResendCooldown))
        {
            return OperationResult.Fail("A code was sent less than 30 seconds ago. Please check your inbox, or wait a moment and try again.");
        }

        foreach (var open in openCodes)
        {
            open.Cancel(now);
        }

        var length = Math.Clamp(settings.Length, 4, 9);
        var code = GenerateCode(length);
        db.EmailOtps.Add(EmailOtp.Create(user.UserId, ComputeHash(settings.HmacKey, user.UserId, code), now.Add(expiry)));
        await db.SaveChangesAsync(cancellationToken);

        var subject = forPasswordReset ? "Your DigiBallot password reset code" : "Your DigiBallot verification code";
        var body = forPasswordReset
            ? $"Hello {user.FullName},\n\n" +
              $"Your DigiBallot password reset code is: {code}\n\n" +
              $"It expires in {expiry.TotalMinutes:0} minutes and can be used once.\n" +
              "If you did not ask to reset your password, you can ignore this email. Your password has not been changed.\n\n" +
              "DigiBallot - academic election simulation (sample data only)."
            : $"Hello {user.FullName},\n\n" +
              $"Your DigiBallot verification code is: {code}\n\n" +
              $"It expires in {expiry.TotalMinutes:0} minutes and can be used once.\n" +
              "If you did not register on DigiBallot, you can ignore this email.\n\n" +
              "DigiBallot - academic election simulation (sample data only).";

        try
        {
            await emailSender.SendAsync(user.Email, subject, body, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sending the OTP email to {Email} failed.", user.Email);
            return OperationResult.Fail("We could not send the verification email right now. Please use 'Send a new code' in a moment.");
        }

        return OperationResult.Ok($"A {length}-digit code was sent to {user.Email}. It expires in {expiry.TotalMinutes:0} minutes.");
    }

    public async Task<OperationResult> VerifyAsync(int userId, string code, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.HmacKey))
        {
            return OperationResult.Fail("Email verification is not configured on this server (missing OTP key).");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail("Your account could not be found. Please register again.");
        }

        if (user.IsEmailVerified)
        {
            return OperationResult.Ok("Your email is already verified.");
        }

        var (failure, otp) = await CheckCodeAsync(userId, code, settings, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        otp!.MarkUsed();
        user.MarkEmailVerified(NowUtc());
        await db.SaveChangesAsync(cancellationToken);

        return OperationResult.Ok("Your email is verified. An administrator will now review your registration.");
    }

    public async Task<OperationResult> VerifyPasswordResetAsync(int userId, string code, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.HmacKey))
        {
            return OperationResult.Fail("Password reset is not configured on this server (missing OTP key). Please contact the administrator.");
        }

        var (failure, otp) = await CheckCodeAsync(userId, code, settings, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        otp!.MarkUsed();
        await db.SaveChangesAsync(cancellationToken);

        return OperationResult.Ok("Code accepted.");
    }

    /// <summary>
    /// The rules shared by email verification and password reset: the newest code of the user must be unused,
    /// not expired, within the attempt limit and equal to the code typed. A wrong code counts as an attempt.
    /// </summary>
    private async Task<(OperationResult? Failure, EmailOtp? Otp)> CheckCodeAsync(
        int userId, string code, OtpOptions settings, CancellationToken cancellationToken)
    {
        var otp = await db.EmailOtps
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.OtpId)
            .FirstOrDefaultAsync(cancellationToken);

        var now = NowUtc();
        if (otp is null || otp.IsUsed)
        {
            return (OperationResult.Fail("There is no active code for your account. Please request a new code."), null);
        }

        if (otp.IsExpired(now))
        {
            return (OperationResult.Fail("This code has expired or was replaced by a newer one. Please request a new code."), null);
        }

        var maxAttempts = Math.Max(1, settings.MaxAttempts);
        if (otp.AttemptCount >= maxAttempts)
        {
            return (OperationResult.Fail("Too many wrong attempts for this code. Please request a new code."), null);
        }

        var expected = ComputeHash(settings.HmacKey, userId, code.Trim());
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(otp.OtpHash)))
        {
            otp.RegisterAttempt();
            await db.SaveChangesAsync(cancellationToken);

            var left = maxAttempts - otp.AttemptCount;
            return (OperationResult.Fail(left > 0
                ? $"That code is not correct. {left} attempt(s) left."
                : "That code is not correct and no attempts are left. Please request a new code."), null);
        }

        return (null, otp);
    }

    /// <summary>datetime2(0) keeps whole seconds, so the clock is truncated to avoid rounding up.</summary>
    private DateTime NowUtc()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
    }

    private static string GenerateCode(int length)
    {
        var upperBound = (int)Math.Pow(10, length);
        return RandomNumberGenerator.GetInt32(0, upperBound).ToString(new string('0', length));
    }

    private static string ComputeHash(string key, int userId, string code)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes($"{userId}:{code}"));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
