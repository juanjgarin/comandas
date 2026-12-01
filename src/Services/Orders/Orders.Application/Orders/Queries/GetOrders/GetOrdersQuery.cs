using Comandas.Orders.Domain.Orders;
using MediatR;

namespace Comandas.Orders.Application.Orders.Queries.GetOrders;

/// <summary>
/// Lists orders, optionally filtered by table and/or status (e.g. the kitchen asks for every Confirmed order).
/// A <c>null</c> filter is not applied.
/// </summary>
public sealed record GetOrdersQuery(int? TableNumber = null, OrderStatus? Status = null)
    : IRequest<IReadOnlyList<OrderDto>>;
