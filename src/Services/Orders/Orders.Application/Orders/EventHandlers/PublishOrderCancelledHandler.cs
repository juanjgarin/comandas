using Comandas.Contracts.Orders;
using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common.Events;
using Comandas.Orders.Domain.Orders.Events;
using MediatR;

namespace Comandas.Orders.Application.Orders.EventHandlers;

/// <summary>
/// Announces a cancellation to other services (step 4.9): the kitchen voids its ticket (a compensating action).
/// Like <see cref="PublishOrderConfirmedHandler"/>, it runs before the commit, so the message is written to the
/// Outbox in the same transaction as the cancellation.
/// </summary>
/// <remarks>
/// Published for every cancellation, also of orders that were never confirmed: Orders does not need to know who
/// cares, and a subscriber that never heard of the order simply has nothing to undo.
/// </remarks>
public sealed class PublishOrderCancelledHandler(IIntegrationEventPublisher publisher, TimeProvider clock)
    : INotificationHandler<BeforeCommitDomainEventNotification<OrderCancelledDomainEvent>>
{
    public Task Handle(BeforeCommitDomainEventNotification<OrderCancelledDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return publisher.PublishAsync(new OrderCancelled(notification.DomainEvent.OrderId, clock.GetUtcNow()), cancellationToken);
    }
}
