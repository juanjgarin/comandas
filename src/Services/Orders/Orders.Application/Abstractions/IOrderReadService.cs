using Comandas.Orders.Application.Orders;
using Comandas.Orders.Domain.Orders;

namespace Comandas.Orders.Application.Abstractions;

/// <summary>
/// Read side of CQRS (decision D5): queries ask for ready-made DTOs and never see aggregates or EF Core.
/// Infrastructure implements it with no-tracking queries projected straight to DTOs, so the database returns
/// only the columns the caller needs. Writes keep using <see cref="IOrderRepository"/>.
/// </summary>
public interface IOrderReadService
{
    /// <returns>The order, or <c>null</c> when it does not exist.</returns>
    Task<OrderDto?> GetByIdAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Orders matching every filter given; a <c>null</c> filter is not applied.</summary>
    Task<IReadOnlyList<OrderDto>> GetOrdersAsync(int? tableNumber, OrderStatus? status, CancellationToken cancellationToken);
}
