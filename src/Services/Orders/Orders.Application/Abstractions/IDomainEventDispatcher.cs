using Comandas.SharedKernel.Domain;

namespace Comandas.Orders.Application.Abstractions;

/// <summary>
/// Announces domain events to whoever listens (Observer pattern), in two phases around the Unit of Work's save.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>Before commit</b>: handlers whose work must be ATOMIC with the change, such as writing an integration
/// event to the Outbox. Their writes are saved in the same transaction; if the save fails, they never happened.</item>
/// <item><b>After commit</b>: side effects (logs, notifications) for changes that really happened.</item>
/// </list>
/// </remarks>
public interface IDomainEventDispatcher
{
    Task DispatchBeforeCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken);

    Task DispatchAfterCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}
