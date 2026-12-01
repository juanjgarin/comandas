using Comandas.Kitchen.Application.Abstractions;
using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Queries;

public sealed class GetTicketsQueryHandler(IKitchenTicketReadService reads) : IRequestHandler<GetTicketsQuery, IReadOnlyList<TicketDto>>
{
    public Task<IReadOnlyList<TicketDto>> Handle(GetTicketsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return reads.GetTicketsAsync(request.Status, cancellationToken);
    }
}
