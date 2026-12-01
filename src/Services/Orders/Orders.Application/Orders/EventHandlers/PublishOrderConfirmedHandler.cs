using Comandas.Contracts.Orders;
using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common;
using Comandas.Orders.Application.Common.Events;
using Comandas.Orders.Domain.Orders.Events;
using MediatR;

namespace Comandas.Orders.Application.Orders.EventHandlers;

/// <summary>
/// Turns the internal domain event into the public integration event: other services learn that an order was
/// confirmed, with what the kitchen needs (items and quantities, no prices). The domain event stays an internal
/// detail; the contract is what other services depend on.
/// </summary>
public sealed class PublishOrderConfirmedHandler(
    IOrderReadService reads,
    IIntegrationEventPublisher publisher,
    TimeProvider clock) : INotificationHandler<DomainEventNotification<OrderConfirmedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<OrderConfirmedDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var orderId = notification.DomainEvent.OrderId;

        // Runs after the save (step 2.10), so the confirmed order is already in the database.
        var order = await reads.GetByIdAsync(orderId, cancellationToken)
            ?? throw NotFoundException.For("Order", orderId);

        var integrationEvent = new OrderConfirmed(
            order.Id,
            order.TableNumber,
            [.. order.Lines.Select(line => new OrderConfirmedLine(line.MenuItemId, line.ItemName, line.Quantity))],
            clock.GetUtcNow());

        await publisher.PublishAsync(integrationEvent, cancellationToken);
    }
}
