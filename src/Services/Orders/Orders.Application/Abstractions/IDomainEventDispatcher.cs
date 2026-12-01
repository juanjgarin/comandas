using Comandas.SharedKernel.Domain;

namespace Comandas.Orders.Application.Abstractions;

/// <summary>
/// Announces domain events to whoever listens (Observer pattern). Called by the Unit of Work right AFTER a
/// successful save, so only changes that really happened are announced.
/// </summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}
