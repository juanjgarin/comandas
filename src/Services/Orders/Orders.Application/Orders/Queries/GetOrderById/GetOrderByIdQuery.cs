using MediatR;

namespace Comandas.Orders.Application.Orders.Queries.GetOrderById;

/// <summary>CQRS query: reads one order. Queries return DTOs and never change state.</summary>
public sealed record GetOrderByIdQuery(Guid OrderId) : IRequest<OrderDto>;
