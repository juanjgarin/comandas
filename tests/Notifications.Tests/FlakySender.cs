using System.Collections.Concurrent;
using Comandas.Notifications.Worker.Sending;

namespace Comandas.Notifications.Tests;

/// <summary>
/// A sender that fails the first <c>failures</c> attempts (like an email provider timing out), then delivers.
/// Records every attempt and every delivered notification.
/// </summary>
internal sealed class FlakySender(int failures) : INotificationSender
{
    private int _attempts;

    public int Attempts => _attempts;

    public ConcurrentQueue<Notification> Delivered { get; } = new();

    public Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _attempts) <= failures)
        {
            throw new HttpRequestException("The mail provider timed out.");
        }

        Delivered.Enqueue(notification);
        return Task.CompletedTask;
    }
}
