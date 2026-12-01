namespace Comandas.Notifications.Worker.Sending;

/// <summary>
/// The "email" of this project: written to the log instead of sent, so the system runs without an SMTP server or
/// credentials. The log line is the proof that the notification would have been sent.
/// </summary>
internal sealed partial class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : INotificationSender
{
    public Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogEmail(logger, notification.Recipient, notification.Subject, notification.Body);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Email to {Recipient}: {Subject} — {Body}")]
    private static partial void LogEmail(ILogger logger, string recipient, string subject, string body);
}
