using DigiBallot.Web.Services.Abstractions;

namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>
/// Development-only sender (decision D13): writes the email, including the OTP, to the console
/// so the project can be demonstrated without Gmail. Never registered outside Development.
/// </summary>
public sealed class ConsoleEmailSender(ILogger<ConsoleEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "DEVELOPMENT EMAIL (SMTP not configured)\n  To:      {To}\n  Subject: {Subject}\n  {Body}",
            to, subject, body);
        return Task.CompletedTask;
    }
}
