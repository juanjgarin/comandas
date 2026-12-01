using Comandas.Orders.Application.Common;
using Comandas.Orders.Domain.Catalog;
using Comandas.Orders.Domain.Orders;
using Comandas.Orders.Domain.Orders.Events;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.Orders.Infrastructure.Persistence.Repositories;
using Comandas.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.IntegrationTests.Persistence;

/// <summary>
/// The Unit of Work announces domain events only AFTER a successful save (decision of step 2.10), each event
/// exactly once, and nothing when the save fails.
/// </summary>
public sealed class DomainEventDispatchTests(SqlServerFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SaveChanges_DispatchesEventsAfterTheDataIsSaved()
    {
        var order = Order.Create(40, "EUR");
        var savedWhenDispatched = false;
        var dispatcher = new RecordingDomainEventDispatcher
        {
            // At dispatch time, ANOTHER context (another connection) must already see the order.
            OnDispatch = async () =>
            {
                await using var otherContext = database.CreateContext();
                savedWhenDispatched = await otherContext.Orders.AnyAsync(o => o.Id == order.Id, Ct);
            },
        };

        await using var context = database.CreateContext();
        new OrderRepository(context).Add(order);
        await new EfUnitOfWork(context, dispatcher).SaveChangesAsync(Ct);

        dispatcher.Dispatched.Should().ContainSingle().Which.Should().Be(new OrderCreatedDomainEvent(order.Id, 40));
        savedWhenDispatched.Should().BeTrue("events announce changes that already happened");
    }

    [Fact]
    public async Task SaveChanges_ClearsEvents_SoTheyAreDispatchedOnlyOnce()
    {
        var order = Order.Create(41, "EUR");
        order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.One);
        var dispatcher = new RecordingDomainEventDispatcher();

        await using var context = database.CreateContext();
        var unitOfWork = new EfUnitOfWork(context, dispatcher);
        new OrderRepository(context).Add(order);
        await unitOfWork.SaveChangesAsync(Ct);

        order.Confirm();
        await unitOfWork.SaveChangesAsync(Ct);

        order.DomainEvents.Should().BeEmpty();
        dispatcher.Dispatched.Should().HaveCount(2);
        dispatcher.Dispatched[0].Should().Be(new OrderCreatedDomainEvent(order.Id, 41));
        dispatcher.Dispatched[1].Should().BeOfType<OrderConfirmedDomainEvent>().Which.OrderId.Should().Be(order.Id);
        dispatcher.BeforeCommit.Should().Equal(dispatcher.Dispatched, "each event goes through both phases, once");
    }

    [Fact]
    public async Task SaveChanges_WhenTheSaveFails_DispatchesNothingAndKeepsTheEvents()
    {
        var order = Order.Create(42, "EUR");
        order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.One);
        await using (var setup = database.CreateContext())
        {
            new OrderRepository(setup).Add(order);
            await new EfUnitOfWork(setup, new RecordingDomainEventDispatcher()).SaveChangesAsync(Ct);
        }

        // Two waiters load the same order; the first one saves, so the second one's save is a concurrency conflict.
        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var orderA = await new OrderRepository(contextA).GetByIdAsync(order.Id, Ct);
        var orderB = await new OrderRepository(contextB).GetByIdAsync(order.Id, Ct);
        orderA!.Confirm();
        await new EfUnitOfWork(contextA, new RecordingDomainEventDispatcher()).SaveChangesAsync(Ct);

        orderB!.Cancel();
        var dispatcherB = new RecordingDomainEventDispatcher();
        var act = () => new EfUnitOfWork(contextB, dispatcherB).SaveChangesAsync(Ct);

        (await act.Should().ThrowAsync<ConcurrencyConflictException>())
            .WithInnerException<DbUpdateConcurrencyException>();
        dispatcherB.Dispatched.Should().BeEmpty("a change that was not saved must not be announced");
        orderB.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<OrderCancelledDomainEvent>();
    }
}
