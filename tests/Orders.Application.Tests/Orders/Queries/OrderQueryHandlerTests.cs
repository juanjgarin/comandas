using Comandas.Orders.Application.Common;
using Comandas.Orders.Application.Orders;
using Comandas.Orders.Application.Orders.Queries.GetOrderById;
using Comandas.Orders.Application.Orders.Queries.GetOrders;
using Comandas.Orders.Application.Tests.Fakes;
using Comandas.Orders.Domain.Orders;

namespace Comandas.Orders.Application.Tests.Orders.Queries;

/// <summary>
/// The query handlers are thin; the projection itself is tested against SQL Server in the integration tests.
/// Here: the application rules around the read (not found, filters passed through).
/// </summary>
public sealed class OrderQueryHandlerTests
{
    private static readonly OrderDto SampleOrder =
        new(Guid.NewGuid(), 4, "Created", "EUR", 20m, null, 0m, 20m, []);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetOrderById_ExistingOrder_ReturnsItsDto()
    {
        var handler = new GetOrderByIdQueryHandler(new FakeOrderReadService(SampleOrder));

        var dto = await handler.Handle(new GetOrderByIdQuery(SampleOrder.Id), Ct);

        dto.Should().Be(SampleOrder);
    }

    [Fact]
    public async Task GetOrderById_UnknownOrder_ThrowsNotFound()
    {
        var handler = new GetOrderByIdQueryHandler(new FakeOrderReadService());

        var act = () => handler.Handle(new GetOrderByIdQuery(Guid.NewGuid()), Ct);

        await act.Should().ThrowAsync<NotFoundException>().WithMessage("Order *");
    }

    [Fact]
    public async Task GetOrders_PassesFiltersToTheReadService()
    {
        var reads = new FakeOrderReadService(SampleOrder);

        var result = await new GetOrdersQueryHandler(reads).Handle(new GetOrdersQuery(4, OrderStatus.Confirmed), Ct);

        reads.LastFilters.Should().Be(((int?)4, (OrderStatus?)OrderStatus.Confirmed));
        result.Should().ContainSingle();
    }

    [Fact]
    public async Task GetOrders_NoFilters_PassesNulls()
    {
        var reads = new FakeOrderReadService();

        await new GetOrdersQueryHandler(reads).Handle(new GetOrdersQuery(), Ct);

        reads.LastFilters.Should().Be(((int?)null, (OrderStatus?)null));
    }
}
