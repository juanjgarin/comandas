using Comandas.SharedKernel.Domain;
using MediatR;

namespace Comandas.Orders.Application.Common.Events;

/// <summary>
/// Wrapper for the BEFORE-commit phase: handlers of this notification run inside the Unit of Work, and whatever they
/// write through the request's DbContext (e.g. Outbox messages) is saved in the same transaction as the change.
/// Handlers here must not cause effects outside the database: the save may still fail.
/// </summary>
public sealed record BeforeCommitDomainEventNotification<TDomainEvent>(TDomainEvent DomainEvent) : INotification
    where TDomainEvent : IDomainEvent;
