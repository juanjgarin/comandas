using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common;
using Comandas.SharedKernel.Domain;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.Infrastructure.Persistence;

/// <summary>
/// Unit of Work over EF Core. The DbContext already tracks every change made through the repositories
/// during a request (they all share the same scoped DbContext); SaveChanges sends them in ONE transaction.
/// Then the domain events raised by the saved aggregates are dispatched (Observer pattern).
/// </summary>
internal sealed class EfUnitOfWork(OrdersDbContext context, IDomainEventDispatcher dispatcher) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        // 1. Save. If it fails (e.g. a concurrency conflict), it throws here: nothing is announced, and the
        //    events stay on the aggregates.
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

        // 2. Collect the events of every tracked aggregate, and clear them so they are announced only once.
        var aggregates = context.ChangeTracker.Entries<IHasDomainEvents>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();

        var domainEvents = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToList();
        aggregates.ForEach(aggregate => aggregate.ClearDomainEvents());

        // 3. Announce them, only now that the change is really in the database (decision of step 2.10).
        //    Known limit: if a handler fails or the process dies here, the reaction is lost although the data
        //    was saved. Phase 4's Outbox makes the events that leave this service reliable.
        await dispatcher.DispatchAsync(domainEvents, cancellationToken);
    }
}
