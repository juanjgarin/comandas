using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Domain.Tickets;
using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Commands;

public sealed class CreateTicketForOrderCommandHandler(IKitchenTicketRepository tickets, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateTicketForOrderCommand>
{
    public async Task Handle(CreateTicketForOrderCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Idempotent consumer: the Inbox already skips a redelivered message, and this check also covers the same
        // order arriving as two different messages. (A unique index on OrderId is the last line of defense.)
        if (await tickets.ExistsForOrderAsync(request.OrderId, cancellationToken))
        {
            return;
        }

        var items = request.Items.Select(item => TicketItem.Of(item.MenuItemId, item.Name, item.Quantity)).ToList();
        tickets.Add(KitchenTicket.Create(request.OrderId, request.TableNumber, items, request.ConfirmedAt));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
