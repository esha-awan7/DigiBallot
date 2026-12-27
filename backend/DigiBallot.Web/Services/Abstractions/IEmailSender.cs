namespace DigiBallot.Web.Services.Abstractions;

/// <summary>
/// Sends a plain-text email. Two implementations (polymorphism): SmtpEmailSender (MailKit)
/// and ConsoleEmailSender (development only, decision D13). Program.cs chooses one from configuration.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}
