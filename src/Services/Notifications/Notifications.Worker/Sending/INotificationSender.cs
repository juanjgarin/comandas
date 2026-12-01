namespace Comandas.Notifications.Worker.Sending;

/// <summary>
/// Strategy + Dependency Inversion: the consumer decides WHAT to say; an implementation decides HOW it is delivered.
/// Changing the channel (real SMTP, SMS) means a new implementation registered in Program.cs, not a new consumer.
/// Implementations throw when delivery fails, so the message is retried.
/// </summary>
public interface INotificationSender
{
    Task SendAsync(Notification notification, CancellationToken cancellationToken);
}
