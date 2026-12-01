using Comandas.Orders.Application.Abstractions;
using Comandas.SharedKernel.Domain;
using MediatR;

namespace Comandas.Orders.Application.Common.Events;

/// <summary>
/// Publishes each domain event as a <see cref="DomainEventNotification{TDomainEvent}"/> through MediatR,
/// which calls every handler subscribed to that event type (none, one or many).
/// </summary>
internal sealed class MediatRDomainEventDispatcher(IPublisher publisher) : IDomainEventDispatcher
{
    public async Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        foreach (var domainEvent in domainEvents)
        {
            // The wrapper must be built with the event's RUNTIME type (e.g. DomainEventNotification<OrderReadyDomainEvent>),
            // not with IDomainEvent; otherwise no handler would match. Hence the one line of reflection.
            var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());

            // Activator returns object? only for Nullable<T>; for this record it always returns an instance.
            var notification = Activator.CreateInstance(notificationType, domainEvent)!;

            await publisher.Publish(notification, cancellationToken);
        }
    }
}
