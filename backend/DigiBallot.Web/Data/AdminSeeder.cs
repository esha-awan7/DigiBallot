using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Services.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DigiBallot.Web.Data;

/// <summary>
/// Creates the first administrator from user-secrets (Seed:AdminName, Seed:AdminEmail, Seed:AdminPassword)
/// when no administrator exists yet. Runs once at application start.
/// </summary>
public sealed class AdminSeeder(
    DigiBallotDbContext db,
    IPasswordHasher<User> passwordHasher,
    IOptions<SeedOptions> seedOptions,
    TimeProvider clock,
    ILogger<AdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin, cancellationToken))
        {
            return;
        }

        var options = seedOptions.Value;
        if (string.IsNullOrWhiteSpace(options.AdminEmail) ||
            string.IsNullOrWhiteSpace(options.AdminPassword) ||
            string.IsNullOrWhiteSpace(options.AdminName))
        {
            logger.LogWarning(
                "No administrator exists and Seed:AdminName / Seed:AdminEmail / Seed:AdminPassword are not all set. " +
                "Set them with dotnet user-secrets (see README.md) and restart.");
            return;
        }

        var email = options.AdminEmail.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            logger.LogWarning("Cannot seed the administrator: the email {Email} is already used by a voter account.", email);
            return;
        }

        var admin = User.NewAdmin(options.AdminName.Trim(), email, clock.GetUtcNow().UtcDateTime);
        admin.PasswordHash = passwordHasher.HashPassword(admin, options.AdminPassword);

        db.Users.Add(admin);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Administrator account {Email} created.", email);
    }
}
