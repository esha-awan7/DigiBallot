using DigiBallot.Web.Services.Abstractions;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace DigiBallot.Web.Services.Infrastructure;

/// <summary>Sends email through SMTP with MailKit (for Gmail: smtp.gmail.com, port 587, an App Password).</summary>
public sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        var smtp = options.Value;
        var from = string.IsNullOrWhiteSpace(smtp.FromAddress) ? smtp.Username : smtp.FromAddress;

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("DigiBallot", from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        using var client = new MailKit.Net.Smtp.SmtpClient();
        await client.ConnectAsync(smtp.Host, smtp.Port, SecureSocketOptions.Auto, cancellationToken);

        if (!string.IsNullOrWhiteSpace(smtp.Username))
        {
            await client.AuthenticateAsync(smtp.Username, smtp.Password, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);

        logger.LogInformation("Email '{Subject}' sent to {To}.", subject, to);
    }
}
