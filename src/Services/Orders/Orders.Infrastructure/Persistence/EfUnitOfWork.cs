using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common;
using Comandas.SharedKernel.Domain;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.Infrastructure.Persistence;

/// <summary>
/// Unit of Work over EF Core. The DbContext already tracks every change made through the repositories
/// during a request (they all share the same scoped DbContext); SaveChanges sends them in ONE transaction.
/// Domain events are dispatched in two phases around that save (Observer pattern).
/// </summary>
internal sealed class EfUnitOfWork(OrdersDbContext context, IDomainEventDispatcher dispatcher) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        // 1. Collect the events of every tracked aggregate.
        var aggregates = context.ChangeTracker.Entries<IHasDomainEvents>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();
        var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToList();

        // 2. Before commit: handlers that must be atomic with the change. Publishing an integration event here writes
        //    an OutboxMessage row through this same DbContext (MassTransit bus outbox, step 4.3).
        await dispatcher.DispatchBeforeCommitAsync(domainEvents, cancellationToken);

        // 3. Save the change AND its Outbox messages in one transaction. If it fails (e.g. a concurrency conflict),
        //    neither is stored, nothing is announced, and the events stay on the aggregates.
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // Translate the EF Core detail into the Application's own exception (the API must not know EF Core).
            throw new ConcurrencyConflictException(
                "The data was changed by someone else since it was loaded. Reload it and try again.", exception);
        }

        // 4. Clear them so they are announced only once, then the after-commit side effects (step 2.10).
        aggregates.ForEach(aggregate => aggregate.ClearDomainEvents());
        await dispatcher.DispatchAfterCommitAsync(domainEvents, cancellationToken);
    }
}
