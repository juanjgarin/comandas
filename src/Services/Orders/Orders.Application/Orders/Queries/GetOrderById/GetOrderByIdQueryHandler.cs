using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common;
using MediatR;

namespace Comandas.Orders.Application.Orders.Queries.GetOrderById;

/// <summary>
/// Thin on purpose: the read work (no tracking, projection) is done by <see cref="IOrderReadService"/>.
/// The handler adds the application rule "an unknown order is a not-found error".
/// </summary>
public sealed class GetOrderByIdQueryHandler(IOrderReadService reads) : IRequestHandler<GetOrderByIdQuery, OrderDto>
{
    public async Task<OrderDto> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await reads.GetByIdAsync(request.OrderId, cancellationToken)
            ?? throw NotFoundException.For("Order", request.OrderId);
    }
}
