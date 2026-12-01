using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Orders;
using Comandas.Orders.Domain.Orders;

namespace Comandas.Orders.Application.Tests.Fakes;

/// <summary>Returns prepared DTOs and records the filters it was asked for.</summary>
internal sealed class FakeOrderReadService(params OrderDto[] orders) : IOrderReadService
{
    public (int? TableNumber, OrderStatus? Status)? LastFilters { get; private set; }

    public Task<OrderDto?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken) =>
        Task.FromResult(orders.FirstOrDefault(order => order.Id == orderId));

    public Task<IReadOnlyList<OrderDto>> GetOrdersAsync(int? tableNumber, OrderStatus? status, CancellationToken cancellationToken)
    {
        LastFilters = (tableNumber, status);
        return Task.FromResult<IReadOnlyList<OrderDto>>(orders);
    }
}
