using System.Security.Claims;
using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>Module M1: voter registration, login and resending the OTP.</summary>
public sealed class AccountService(
    DigiBallotDbContext db,
    IPasswordHasher<User> passwordHasher,
    IOtpService otpService,
    TimeProvider clock) : IAccountService
{
    private const string InvalidLogin = "Invalid email or password.";

    public async Task<OperationResult<ClaimsPrincipal>> RegisterVoterAsync(RegisterViewModel model, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(model.Email);
        var cnic = model.SampleCnic.Trim();

        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            return OperationResult<ClaimsPrincipal>.Fail("An account with this email already exists. Please log in instead.");
        }

        if (await db.Voters.AnyAsync(v => v.SampleCnic == cnic, cancellationToken))
        {
            return OperationResult<ClaimsPrincipal>.Fail("This sample CNIC is already registered.");
        }

        var na = await db.Constituencies.Include(c => c.City)
            .FirstOrDefaultAsync(c => c.ConstituencyId == model.NaConstituencyId, cancellationToken);
        var pa = await db.Constituencies.Include(c => c.City)
            .FirstOrDefaultAsync(c => c.ConstituencyId == model.PaConstituencyId, cancellationToken);

        if (na is null || na.Type != ConstituencyType.NA)
        {
            return OperationResult<ClaimsPrincipal>.Fail("Please select a valid National Assembly (NA) constituency.");
        }

        if (pa is null || pa.Type != ConstituencyType.PA)
        {
            return OperationResult<ClaimsPrincipal>.Fail("Please select a valid Provincial Assembly (PA) constituency.");
        }

        if (na.City.ProvinceId != pa.City.ProvinceId)
        {
            return OperationResult<ClaimsPrincipal>.Fail("Your NA and PA constituencies must be in the same province.");
        }

        var user = User.NewVoter(model.FullName.Trim(), email, clock.GetUtcNow().UtcDateTime);
        user.PasswordHash = passwordHasher.HashPassword(user, model.Password);

        var voter = new Voter
        {
            User = user,
            SampleCnic = cnic,
            UnionCouncil = model.UnionCouncil.Trim(),
            PollingStationNo = model.PollingStationNo.Trim()
        };
        voter.Constituencies.Add(new VoterConstituency { ConstituencyType = ConstituencyType.NA, ConstituencyId = na.ConstituencyId });
        voter.Constituencies.Add(new VoterConstituency { ConstituencyType = ConstituencyType.PA, ConstituencyId = pa.ConstituencyId });

        db.Voters.Add(voter);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
        {
            return OperationResult<ClaimsPrincipal>.Fail("This email or sample CNIC is already registered.");
        }

        var sent = await otpService.IssueAsync(user, cancellationToken);

        return OperationResult<ClaimsPrincipal>.Ok(BuildPrincipal(user, voter.VoterId), sent.Message);
    }

    public async Task<OperationResult<ClaimsPrincipal>> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeEmail(email);
        var user = await db.Users
            .Include(u => u.Voter)
            .FirstOrDefaultAsync(u => u.Email == normalized, cancellationToken);

        if (user is null || !user.CanSignIn)
        {
            return OperationResult<ClaimsPrincipal>.Fail(InvalidLogin);
        }

        PasswordVerificationResult check;
        try
        {
            check = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        }
        catch (FormatException)
        {
            check = PasswordVerificationResult.Failed;
        }

        if (check == PasswordVerificationResult.Failed)
        {
            return OperationResult<ClaimsPrincipal>.Fail(InvalidLogin);
        }

        if (check == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (user.Role == UserRole.Voter && user.Voter is null)
        {
            return OperationResult<ClaimsPrincipal>.Fail("This voter account has no voter profile. Please contact the administrator.");
        }

        return OperationResult<ClaimsPrincipal>.Ok(BuildPrincipal(user, user.Voter?.VoterId));
    }

    public async Task<OperationResult> ResendOtpAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail("Your account could not be found.");
        }

        if (user.IsEmailVerified)
        {
            return OperationResult.Fail("Your email is already verified.");
        }

        return await otpService.IssueAsync(user, cancellationToken);
    }

    public async Task<OperationResult> RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeEmail(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized && u.Role == UserRole.Voter, cancellationToken);

        if (user is not null && user.CanSignIn)
        {
            /* The result is ignored on purpose: the page must look the same whether or not the email exists. */
            await otpService.IssuePasswordResetAsync(user, cancellationToken);
        }

        return OperationResult.Ok("If a voter account exists for that email, a 6-digit code has been sent to it. The code expires in 5 minutes.");
    }

    public async Task<OperationResult> ResetPasswordAsync(string email, string code, string newPassword, CancellationToken cancellationToken = default)
    {
        const string notAccepted = "The email or the code is not correct. Please check them, or request a new code.";

        var normalized = NormalizeEmail(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized && u.Role == UserRole.Voter, cancellationToken);
        if (user is null || !user.CanSignIn)
        {
            return OperationResult.Fail(notAccepted);
        }

        var checkedCode = await otpService.VerifyPasswordResetAsync(user.UserId, code, cancellationToken);
        if (!checkedCode.Succeeded)
        {
            return checkedCode;
        }

        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        await db.SaveChangesAsync(cancellationToken);

        return OperationResult.Ok("Your password was changed. Please log in with your new password.");
    }

    public Task<bool> IsEmailVerifiedAsync(int userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking().AnyAsync(u => u.UserId == userId && u.IsEmailVerified, cancellationToken);

    public Task<string?> GetEmailAsync(int userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => (string?)u.Email)
            .FirstOrDefaultAsync(cancellationToken);

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    /// <summary>The cookie identity: user id, name, email, role and (for voters) the voter id.</summary>
    private static ClaimsPrincipal BuildPrincipal(User user, int? voterId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        if (voterId.HasValue)
        {
            claims.Add(new Claim(AppClaimTypes.VoterId, voterId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }
}
