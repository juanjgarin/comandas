using Comandas.Orders.Domain.Discounts;
using Comandas.Orders.Domain.Catalog;
using Comandas.Orders.Domain.Orders;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.Orders.Infrastructure.Persistence.Queries;
using Comandas.Orders.Infrastructure.Persistence.Repositories;
using Comandas.SharedKernel.ValueObjects;

namespace Comandas.Orders.IntegrationTests.Persistence;

/// <summary>
/// The read side against real SQL Server: the projection must produce exactly what the domain would
/// calculate, filters must be applied in SQL, and nothing may be tracked.
/// </summary>
/// <remarks>
/// The database is shared by every test in the run, so list tests use table numbers no other test uses
/// (7xx) and assert on their own orders only.
/// </remarks>
public sealed class OrderReadServiceTests(SqlServerFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetById_OrderWithLinesAndDiscount_MatchesWhatTheDomainCalculates()
    {
        var soda = TestCatalog.Dish("Soda", Money.Of(2.50m, "EUR"));
        soda.EnableTwoForOne();
        var order = Order.Create(700, "EUR");
        order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.Of(2));
        order.AddItem(soda, Quantity.Of(3));
        order.ApplyDiscount(new PercentageDiscount(10m));
        await SaveNewAsync(order);

        await using var context = database.CreateContext();
        var dto = await new OrderReadService(context).GetByIdAsync(order.Id, Ct);

        dto.Should().NotBeNull();
        dto!.TableNumber.Should().Be(700);
        dto.Status.Should().Be("Created");
        dto.Currency.Should().Be("EUR");
        dto.Subtotal.Should().Be(order.Subtotal.Amount).And.Be(27.50m);
        dto.DiscountDescription.Should().Be("10% off");
        dto.DiscountAmount.Should().Be(order.Discount!.Amount.Amount).And.Be(2.75m); // Applied above.
        dto.Total.Should().Be(order.Total.Amount).And.Be(24.75m);
        dto.Lines.Should().BeEquivalentTo(
            [
                new { ItemName = "Burger", UnitPrice = 10m, Quantity = 2, LineTotal = 20m },
                new { ItemName = "Soda", UnitPrice = 2.50m, Quantity = 3, LineTotal = 7.50m },
            ],
            options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task GetById_OrderWithoutLinesOrDiscount_ReturnsZeros()
    {
        var order = Order.Create(701, "EUR");
        await SaveNewAsync(order);

        await using var context = database.CreateContext();
        var dto = await new OrderReadService(context).GetByIdAsync(order.Id, Ct);

        dto!.Lines.Should().BeEmpty();
        dto.Subtotal.Should().Be(0m);
        dto.DiscountDescription.Should().BeNull();
        dto.DiscountAmount.Should().Be(0m);
        dto.Total.Should().Be(0m);
    }

    [Fact]
    public async Task GetById_UnknownOrder_ReturnsNull()
    {
        await using var context = database.CreateContext();

        var dto = await new OrderReadService(context).GetByIdAsync(Guid.NewGuid(), Ct);

        dto.Should().BeNull();
    }

    [Fact]
    public async Task Reads_DoNotTrackAnything()
    {
        var order = Order.Create(702, "EUR");
        order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.One);
        await SaveNewAsync(order);

        await using var context = database.CreateContext();
        await new OrderReadService(context).GetByIdAsync(order.Id, Ct);
        await new OrderReadService(context).GetOrdersAsync(702, null, Ct);

        context.ChangeTracker.Entries().Should().BeEmpty("a read must not cost EF a change-tracking snapshot");
    }

    [Fact]
    public async Task GetOrders_FilterByTable_ReturnsOnlyThatTable()
    {
        var atTable = await SaveOrderAsync(710, confirm: false);
        var otherTable = await SaveOrderAsync(711, confirm: false);

        await using var context = database.CreateContext();
        var result = await new OrderReadService(context).GetOrdersAsync(710, null, Ct);

        result.Select(dto => dto.Id).Should().Equal(atTable);
        result.Select(dto => dto.Id).Should().NotContain(otherTable);
    }

    [Fact]
    public async Task GetOrders_FilterByStatus_ReturnsOnlyThatStatus()
    {
        var confirmed = await SaveOrderAsync(720, confirm: true);
        var created = await SaveOrderAsync(720, confirm: false);

        await using var context = database.CreateContext();
        var result = await new OrderReadService(context).GetOrdersAsync(null, OrderStatus.Confirmed, Ct);

        result.Should().OnlyContain(dto => dto.Status == "Confirmed");
        result.Select(dto => dto.Id).Should().Contain(confirmed).And.NotContain(created);
    }

    [Fact]
    public async Task GetOrders_BothFilters_AreCombined()
    {
        var match = await SaveOrderAsync(730, confirm: true);
        await SaveOrderAsync(730, confirm: false);
        await SaveOrderAsync(731, confirm: true);

        await using var context = database.CreateContext();
        var result = await new OrderReadService(context).GetOrdersAsync(730, OrderStatus.Confirmed, Ct);

        result.Select(dto => dto.Id).Should().Equal(match);
    }

    private async Task<Guid> SaveOrderAsync(int tableNumber, bool confirm)
    {
        var order = Order.Create(tableNumber, "EUR");
        order.AddItem(TestCatalog.Dish("Burger", Money.Of(10m, "EUR")), Quantity.One);
        if (confirm)
        {
            order.Confirm();
        }

        await SaveNewAsync(order);
        return order.Id;
    }

    private async Task SaveNewAsync(Order order)
    {
        await using var context = database.CreateContext();
        new OrderRepository(context).Add(order);
        await new EfUnitOfWork(context, new RecordingDomainEventDispatcher()).SaveChangesAsync(Ct);
    }
}
