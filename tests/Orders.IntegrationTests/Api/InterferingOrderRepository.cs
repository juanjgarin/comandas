using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Domain.Orders;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.Orders.Infrastructure.Persistence.Repositories;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Makes a concurrency conflict DETERMINISTIC over HTTP: right after the request loads the order, "another
/// waiter" changes the same order through a separate connection and saves. When the request then saves,
/// its RowVersion is stale. Racing two real HTTP requests would only fail sometimes.
/// </summary>
internal sealed class InterferingOrderRepository(OrdersDbContext context, SqlServerFixture database) : IOrderRepository
{
    private readonly OrderRepository _inner = new(context);

    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var order = await _inner.GetByIdAsync(id, cancellationToken);

        await using var otherWaiter = database.CreateContext();
        var sameOrder = await new OrderRepository(otherWaiter).GetByIdAsync(id, cancellationToken);
        sameOrder!.Confirm(); // The test creates the order with one line, so it can be confirmed.
        await new EfUnitOfWork(otherWaiter, new RecordingDomainEventDispatcher()).SaveChangesAsync(cancellationToken);

        return order;
    }

    public void Add(Order order) => _inner.Add(order);
}
