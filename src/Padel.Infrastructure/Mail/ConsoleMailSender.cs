using Microsoft.Extensions.Logging;
using Padel.Application;

namespace Padel.Infrastructure.Mail;

/// <summary>Development sender: writes the mail to the log instead of sending it.</summary>
public sealed partial class ConsoleMailSender(ILogger<ConsoleMailSender> logger) : IMailSender
{
    public Task SendAsync(MailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        Log(logger, message.ToEmail, message.Subject, message.Body);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "MAIL to {To} | {Subject} | {Body}")]
    private static partial void Log(ILogger logger, string to, string subject, string body);
}
