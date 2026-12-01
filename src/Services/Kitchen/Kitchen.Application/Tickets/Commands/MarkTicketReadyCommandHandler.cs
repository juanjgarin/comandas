using Comandas.Contracts.Kitchen;
using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Application.Common;
using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Commands;

public sealed class MarkTicketReadyCommandHandler(
    IKitchenTicketRepository tickets,
    IUnitOfWork unitOfWork,
    IIntegrationEventPublisher publisher,
    TimeProvider clock,
    IKitchenBoardNotifier board) : IRequestHandler<MarkTicketReadyCommand>
{
    public async Task Handle(MarkTicketReadyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var ticket = await tickets.GetByIdAsync(request.TicketId, cancellationToken)
            ?? throw NotFoundException.For("Ticket", request.TicketId);
        var now = clock.GetUtcNow();

        ticket.MarkReady(now);

        await publisher.PublishAsync(new OrderReady(ticket.OrderId, ticket.TableNumber, now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await board.TicketChangedAsync(ticket.Id, cancellationToken);
    }
}
