using System.Globalization;
using Comandas.Contracts.Kitchen;
using Comandas.Notifications.Worker.Sending;
using MassTransit;
using Microsoft.Extensions.Options;

namespace Comandas.Notifications.Worker.Messaging;

/// <summary>
/// Queue "notifications-order-ready": its own copy of every OrderReady (Orders gets another). Turns the fact into
/// a message for people; how it travels is the sender's business.
/// </summary>
/// <remarks>
/// No database, so no Inbox: a message delivered twice sends the notice twice. For "your dish is ready" that is an
/// acceptable trade-off; a payment receipt would need deduplication.
/// </remarks>
internal sealed class OrderReadyConsumer(INotificationSender sender, IOptions<NotificationOptions> options) : IConsumer<OrderReady>
{
    public Task Consume(ConsumeContext<OrderReady> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var ready = context.Message;

        var notification = new Notification(
            options.Value.FloorStaffRecipient,
            string.Create(CultureInfo.InvariantCulture, $"Table {ready.TableNumber}: order ready"),
            string.Create(CultureInfo.InvariantCulture, $"The order for table {ready.TableNumber} is ready at the pass (order {ready.OrderId})."));

        return sender.SendAsync(notification, context.CancellationToken);
    }
}
