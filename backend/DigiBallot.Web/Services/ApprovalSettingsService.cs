using DigiBallot.Web.Data;
using DigiBallot.Web.Domain.Entities;
using DigiBallot.Web.Domain.Enums;
using DigiBallot.Web.Models;
using DigiBallot.Web.Models.Common;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Services;

/// <summary>Stores the voter-approval rule in dbo.AppSettings (two rows: ApprovalMode and ApprovalDelayMinutes).</summary>
public sealed class ApprovalSettingsService(
    DigiBallotDbContext db,
    TimeProvider clock,
    ILogger<ApprovalSettingsService> logger) : IApprovalSettingsService
{
    private const string ModeKey = "ApprovalMode";
    private const string DelayKey = "ApprovalDelayMinutes";

    public async Task<ApprovalSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var rows = await db.AppSettings.AsNoTracking()
                .Where(s => s.SettingKey == ModeKey || s.SettingKey == DelayKey)
                .ToListAsync(cancellationToken);

            var mode = ApprovalSettings.Default.Mode;
            var delay = ApprovalSettings.Default.DelayMinutes;

            var modeText = rows.FirstOrDefault(r => r.SettingKey == ModeKey)?.SettingValue;
            if (Enum.TryParse<ApprovalMode>(modeText, ignoreCase: true, out var parsedMode) && Enum.IsDefined(parsedMode))
            {
                mode = parsedMode;
            }

            var delayText = rows.FirstOrDefault(r => r.SettingKey == DelayKey)?.SettingValue;
            if (int.TryParse(delayText, out var parsedDelay)
                && parsedDelay is >= ApprovalSettings.MinDelayMinutes and <= ApprovalSettings.MaxDelayMinutes)
            {
                delay = parsedDelay;
            }

            return new ApprovalSettings(mode, delay);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* Most likely database/DigiBallot_ApprovalSettings.sql has not been run yet: keep the original behaviour. */
            logger.LogWarning(ex, "Could not read dbo.AppSettings. Using manual approval. Has database/DigiBallot_ApprovalSettings.sql been run?");
            return ApprovalSettings.Default;
        }
    }

    public async Task<OperationResult> SaveAsync(ApprovalSettings settings, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(settings.Mode))
        {
            return OperationResult.Fail("Please choose one of the approval modes.");
        }

        if (settings.DelayMinutes is < ApprovalSettings.MinDelayMinutes or > ApprovalSettings.MaxDelayMinutes)
        {
            return OperationResult.Fail($"The delay must be between {ApprovalSettings.MinDelayMinutes} and {ApprovalSettings.MaxDelayMinutes} minutes.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        await UpsertAsync(ModeKey, settings.Mode.ToString(), now, cancellationToken);
        await UpsertAsync(DelayKey, settings.DelayMinutes.ToString(), now, cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Saving the approval settings failed.");
            db.ChangeTracker.Clear();
            return OperationResult.Fail("The settings could not be saved. Has database/DigiBallot_ApprovalSettings.sql been run in SSMS?");
        }

        return OperationResult.Ok(settings.Mode switch
        {
            ApprovalMode.Instant => "Saved. New voters are approved as soon as they verify their email.",
            ApprovalMode.Delayed => $"Saved. New voters are approved automatically {settings.DelayMinutes} minute(s) after they verify their email.",
            _ => "Saved. New voters stay Pending until an administrator approves them."
        });
    }

    private async Task UpsertAsync(string key, string value, DateTime now, CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.FirstOrDefaultAsync(s => s.SettingKey == key, cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSetting { SettingKey = key, SettingValue = value, UpdatedAt = now });
        }
        else
        {
            row.SettingValue = value;
            row.UpdatedAt = now;
        }
    }
}
