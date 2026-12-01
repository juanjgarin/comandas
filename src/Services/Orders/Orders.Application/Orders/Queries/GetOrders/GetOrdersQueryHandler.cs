using Comandas.Orders.Application.Abstractions;
using MediatR;

namespace Comandas.Orders.Application.Orders.Queries.GetOrders;

public sealed class GetOrdersQueryHandler(IOrderReadService reads)
    : IRequestHandler<GetOrdersQuery, IReadOnlyList<OrderDto>>
{
    public Task<IReadOnlyList<OrderDto>> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return reads.GetOrdersAsync(request.TableNumber, request.Status, cancellationToken);
    }
}
