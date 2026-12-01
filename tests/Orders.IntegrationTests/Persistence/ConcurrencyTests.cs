using Comandas.Orders.Application.Common;
using Comandas.Orders.Domain.Catalog;
using Comandas.Orders.Domain.Orders;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.Orders.Infrastructure.Persistence.Repositories;
using Comandas.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.IntegrationTests.Persistence;

/// <summary>
/// Optimistic concurrency with RowVersion: two users load the same order; the first save wins and the
/// second gets ConcurrencyConflictException (wrapping EF's DbUpdateConcurrencyException) instead of silently
/// overwriting (a "lost update").
/// </summary>
public sealed class ConcurrencyTests(SqlServerFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ConflictingStatusChanges_SecondSaveThrowsConcurrencyException()
    {
        var order = Order.Create(21, "EUR");
        order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.One);
        await using (var context = database.CreateContext())
        {
            new OrderRepository(context).Add(order);
            await new EfUnitOfWork(context, new RecordingDomainEventDispatcher()).SaveChangesAsync(Ct);
        }

        // Waiter A and waiter B both open the same order (same RowVersion).
        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var orderSeenByA = await new OrderRepository(contextA).GetByIdAsync(order.Id, Ct);
        var orderSeenByB = await new OrderRepository(contextB).GetByIdAsync(order.Id, Ct);

        // A confirms first: SQL Server bumps the RowVersion.
        orderSeenByA!.Confirm();
        await new EfUnitOfWork(contextA, new RecordingDomainEventDispatcher()).SaveChangesAsync(Ct);

        // B, still holding the old RowVersion, tries to cancel: rejected.
        orderSeenByB!.Cancel();
        var act = () => new EfUnitOfWork(contextB, new RecordingDomainEventDispatcher()).SaveChangesAsync(Ct);

        (await act.Should().ThrowAsync<ConcurrencyConflictException>())
            .WithInnerException<DbUpdateConcurrencyException>();

        await using var readContext = database.CreateContext();
        var stored = await new OrderRepository(readContext).GetByIdAsync(order.Id, Ct);
        stored!.Status.Should().Be(OrderStatus.Confirmed, "the first save won; nothing was silently overwritten");
    }

    // --- Gap found in 1.16, closed in 2.12: changes to the LINES only must also be protected. RowVersion lives
    //     on the Orders row, so a line-only save has to "touch" the order to be checked against it. ---

    [Fact]
    public async Task ConflictingLineQuantityChanges_SecondSaveThrows()
    {
        var (orderId, lineId) = await SaveOrderWithOneLineAsync(tableNumber: 22);
        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var orderSeenByA = await new OrderRepository(contextA).GetByIdAsync(orderId, Ct);
        var orderSeenByB = await new OrderRepository(contextB).GetByIdAsync(orderId, Ct);

        orderSeenByA!.ChangeLineQuantity(lineId, Quantity.Of(2));
        await SaveAsync(contextA);

        orderSeenByB!.ChangeLineQuantity(lineId, Quantity.Of(5));
        var act = () => SaveAsync(contextB);

        await act.Should().ThrowAsync<ConcurrencyConflictException>("otherwise B silently overwrites A (lost update)");
        (await LoadAsync(orderId)).Lines.Single().Quantity.Should().Be(Quantity.Of(2));
    }

    [Fact]
    public async Task AddingALineToAnOrderConfirmedMeanwhile_Throws()
    {
        // The dangerous case: B still sees the order as Created, so the DOMAIN allows the new line in memory.
        // Only the database version check can notice that A confirmed it in between.
        var (orderId, _) = await SaveOrderWithOneLineAsync(tableNumber: 23);
        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var orderSeenByA = await new OrderRepository(contextA).GetByIdAsync(orderId, Ct);
        var orderSeenByB = await new OrderRepository(contextB).GetByIdAsync(orderId, Ct);

        orderSeenByA!.Confirm();
        await SaveAsync(contextA);

        orderSeenByB!.AddItem(TestCatalog.Dish("Fries", Money.Of(3.50m, "EUR")), Quantity.One);
        var act = () => SaveAsync(contextB);

        await act.Should().ThrowAsync<ConcurrencyConflictException>();
        (await LoadAsync(orderId)).Lines.Should().ContainSingle("a confirmed order must not gain lines");
    }

    [Fact]
    public async Task RemovingALineChangedMeanwhile_Throws()
    {
        var (orderId, lineId) = await SaveOrderWithOneLineAsync(tableNumber: 24);
        await using var contextA = database.CreateContext();
        await using var contextB = database.CreateContext();
        var orderSeenByA = await new OrderRepository(contextA).GetByIdAsync(orderId, Ct);
        var orderSeenByB = await new OrderRepository(contextB).GetByIdAsync(orderId, Ct);

        orderSeenByA!.ChangeLineQuantity(lineId, Quantity.Of(3));
        await SaveAsync(contextA);

        orderSeenByB!.RemoveLine(lineId);
        var act = () => SaveAsync(contextB);

        await act.Should().ThrowAsync<ConcurrencyConflictException>();
        (await LoadAsync(orderId)).Lines.Should().ContainSingle();
    }

    [Fact]
    public async Task LineChange_BumpsTheOrderRowVersion()
    {
        var (orderId, lineId) = await SaveOrderWithOneLineAsync(tableNumber: 25);
        var before = await ReadRowVersionAsync(orderId);

        await using (var context = database.CreateContext())
        {
            var order = await new OrderRepository(context).GetByIdAsync(orderId, Ct);
            order!.ChangeLineQuantity(lineId, Quantity.Of(4));
            await SaveAsync(context);
        }

        (await ReadRowVersionAsync(orderId)).Should().NotEqual(before, "the whole aggregate is versioned through its root");
    }

    private async Task<(Guid OrderId, Guid LineId)> SaveOrderWithOneLineAsync(int tableNumber)
    {
        var order = Order.Create(tableNumber, "EUR");
        var line = order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.One);
        await using var context = database.CreateContext();
        new OrderRepository(context).Add(order);
        await SaveAsync(context);
        return (order.Id, line.Id);
    }

    private static Task SaveAsync(OrdersDbContext context) =>
        new EfUnitOfWork(context, new RecordingDomainEventDispatcher()).SaveChangesAsync(Ct);

    private async Task<Order> LoadAsync(Guid orderId)
    {
        await using var context = database.CreateContext();
        return (await new OrderRepository(context).GetByIdAsync(orderId, Ct))!; // Saved by the test itself.
    }

    private async Task<byte[]> ReadRowVersionAsync(Guid orderId)
    {
        await using var context = database.CreateContext();
        return await context.Database
            .SqlQuery<byte[]>($"SELECT [RowVersion] AS [Value] FROM [Orders] WHERE [Id] = {orderId}")
            .SingleAsync(Ct);
    }
}
