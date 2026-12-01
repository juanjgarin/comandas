using Comandas.Contracts.Orders;
using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common.Events;
using Comandas.Orders.Domain.Orders.Events;
using MediatR;

namespace Comandas.Orders.Application.Orders.EventHandlers;

/// <summary>
/// Turns the internal domain event into the public integration event: other services learn that an order was
/// confirmed, with what the kitchen needs (items and quantities, no prices).
/// </summary>
/// <remarks>
/// Runs BEFORE the commit (step 4.3): the publisher writes the message to the Outbox through the same DbContext,
/// so the order and its message are saved in one transaction, and the message is delivered to RabbitMQ afterwards,
/// even if the broker is down right now. If the save fails, the message was never written.
/// </remarks>
public sealed class PublishOrderConfirmedHandler(IIntegrationEventPublisher publisher, TimeProvider clock)
    : INotificationHandler<BeforeCommitDomainEventNotification<OrderConfirmedDomainEvent>>
{
    public Task Handle(BeforeCommitDomainEventNotification<OrderConfirmedDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var confirmed = notification.DomainEvent;

        var integrationEvent = new OrderConfirmed(
            confirmed.OrderId,
            confirmed.TableNumber,
            [.. confirmed.Items.Select(item => new OrderConfirmedLine(item.MenuItemId, item.ItemName, item.Quantity))],
            clock.GetUtcNow());

        return publisher.PublishAsync(integrationEvent, cancellationToken);
    }
}
