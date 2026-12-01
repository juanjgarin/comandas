using Comandas.Orders.Application.Common.Events;
using Comandas.Orders.Domain.Orders.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Comandas.Orders.Application.Orders.EventHandlers;

/// <summary>
/// Sample Observer: writes the order's lifecycle to the log. Neither the Order nor the command handlers know
/// it exists; a new reaction (notify the kitchen, phase 4) is just another handler like this one.
/// </summary>
/// <remarks>
/// Logging uses the <see cref="LoggerMessageAttribute"/> source generator: the message template is parsed at
/// compile time, and nothing is formatted or allocated when the log level is disabled.
/// </remarks>
public sealed partial class LogOrderLifecycleHandler(ILogger<LogOrderLifecycleHandler> logger) :
    INotificationHandler<DomainEventNotification<OrderCreatedDomainEvent>>,
    INotificationHandler<DomainEventNotification<OrderConfirmedDomainEvent>>,
    INotificationHandler<DomainEventNotification<OrderPreparationStartedDomainEvent>>,
    INotificationHandler<DomainEventNotification<OrderReadyDomainEvent>>,
    INotificationHandler<DomainEventNotification<OrderDeliveredDomainEvent>>,
    INotificationHandler<DomainEventNotification<OrderCancelledDomainEvent>>
{
    public Task Handle(DomainEventNotification<OrderCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogOrderCreated(logger, notification.DomainEvent.OrderId, notification.DomainEvent.TableNumber);
        return Task.CompletedTask;
    }

    public Task Handle(DomainEventNotification<OrderConfirmedDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogOrderConfirmed(logger, notification.DomainEvent.OrderId, notification.DomainEvent.TableNumber);
        return Task.CompletedTask;
    }

    public Task Handle(DomainEventNotification<OrderPreparationStartedDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogPreparationStarted(logger, notification.DomainEvent.OrderId);
        return Task.CompletedTask;
    }

    public Task Handle(DomainEventNotification<OrderReadyDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogOrderReady(logger, notification.DomainEvent.OrderId, notification.DomainEvent.TableNumber);
        return Task.CompletedTask;
    }

    public Task Handle(DomainEventNotification<OrderDeliveredDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogOrderDelivered(logger, notification.DomainEvent.OrderId);
        return Task.CompletedTask;
    }

    public Task Handle(DomainEventNotification<OrderCancelledDomainEvent> notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogOrderCancelled(logger, notification.DomainEvent.OrderId);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} created for table {TableNumber}")]
    private static partial void LogOrderCreated(ILogger logger, Guid orderId, int tableNumber);

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} for table {TableNumber} confirmed")]
    private static partial void LogOrderConfirmed(ILogger logger, Guid orderId, int tableNumber);

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} preparation started")]
    private static partial void LogPreparationStarted(ILogger logger, Guid orderId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} for table {TableNumber} is ready")]
    private static partial void LogOrderReady(ILogger logger, Guid orderId, int tableNumber);

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} delivered")]
    private static partial void LogOrderDelivered(ILogger logger, Guid orderId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} cancelled")]
    private static partial void LogOrderCancelled(ILogger logger, Guid orderId);
}
