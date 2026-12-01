using Comandas.Orders.Application.Abstractions;
using Comandas.SharedKernel.Domain;
using MediatR;

namespace Comandas.Orders.Application.Common.Events;

/// <summary>
/// Publishes each domain event through MediatR, wrapped in the notification type of the phase:
/// <see cref="BeforeCommitDomainEventNotification{TDomainEvent}"/> or <see cref="DomainEventNotification{TDomainEvent}"/>.
/// MediatR then calls every handler subscribed to that wrapper and event type (none, one or many).
/// </summary>
internal sealed class MediatRDomainEventDispatcher(IPublisher publisher) : IDomainEventDispatcher
{
    public Task DispatchBeforeCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken) =>
        PublishAsync(typeof(BeforeCommitDomainEventNotification<>), domainEvents, cancellationToken);

    public Task DispatchAfterCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken) =>
        PublishAsync(typeof(DomainEventNotification<>), domainEvents, cancellationToken);

    private async Task PublishAsync(Type wrapperType, IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        foreach (var domainEvent in domainEvents)
        {
            // The wrapper must be built with the event's RUNTIME type (e.g. DomainEventNotification<OrderReadyDomainEvent>),
            // not with IDomainEvent; otherwise no handler would match. Hence the one line of reflection.
            var notificationType = wrapperType.MakeGenericType(domainEvent.GetType());

            // Activator returns object? only for Nullable<T>; for these records it always returns an instance.
            var notification = Activator.CreateInstance(notificationType, domainEvent)!;

            await publisher.Publish(notification, cancellationToken);
        }
    }
}
