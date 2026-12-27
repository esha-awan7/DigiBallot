using DigiBallot.Web.Services.Abstractions;

namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>
/// Background job for the "After a delay" approval mode: every 10 seconds it approves the Pending voters
/// whose email was verified at least the configured number of minutes ago. It does nothing in the other modes.
/// </summary>
public sealed class ApprovalWorker(IServiceScopeFactory scopeFactory, ILogger<ApprovalWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var voters = scope.ServiceProvider.GetRequiredService<IVoterService>();
                    var approved = await voters.ApproveDueAsync(stoppingToken);
                    if (approved > 0)
                    {
                        logger.LogInformation("Automatically approved {Count} voter(s) after the approval delay.", approved);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "The automatic approval check failed. It will try again shortly.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            /* The application is shutting down. */
        }
    }
}
