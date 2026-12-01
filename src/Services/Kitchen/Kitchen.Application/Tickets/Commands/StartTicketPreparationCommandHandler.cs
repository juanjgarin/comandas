using Comandas.Contracts.Kitchen;
using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Application.Common;
using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Commands;

public sealed class StartTicketPreparationCommandHandler(
    IKitchenTicketRepository tickets,
    IUnitOfWork unitOfWork,
    IIntegrationEventPublisher publisher,
    TimeProvider clock,
    IKitchenBoardNotifier board) : IRequestHandler<StartTicketPreparationCommand>
{
    public async Task Handle(StartTicketPreparationCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var ticket = await tickets.GetByIdAsync(request.TicketId, cancellationToken)
            ?? throw NotFoundException.For("Ticket", request.TicketId);
        var now = clock.GetUtcNow();

        ticket.StartPreparation(now);

        // To the Outbox before the save: the state change and its announcement are committed together.
        await publisher.PublishAsync(new OrderPreparationStarted(ticket.OrderId, now), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await board.TicketChangedAsync(ticket.Id, cancellationToken);
    }
}
