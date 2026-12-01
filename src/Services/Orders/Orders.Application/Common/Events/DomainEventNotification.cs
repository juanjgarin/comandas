using Comandas.SharedKernel.Domain;
using MediatR;

namespace Comandas.Orders.Application.Common.Events;

/// <summary>
/// Adapter (wrapper) that turns a framework-free domain event into a MediatR notification.
/// The domain never references MediatR; only this layer does (enforced by the architecture tests).
/// A handler subscribes to one event with <c>INotificationHandler&lt;DomainEventNotification&lt;OrderReadyDomainEvent&gt;&gt;</c>.
/// </summary>
public sealed record DomainEventNotification<TDomainEvent>(TDomainEvent DomainEvent) : INotification
    where TDomainEvent : IDomainEvent;
