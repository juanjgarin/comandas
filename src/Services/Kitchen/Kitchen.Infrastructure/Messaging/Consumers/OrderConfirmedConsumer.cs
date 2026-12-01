using Comandas.Contracts.Orders;
using Comandas.Kitchen.Application.Tickets;
using Comandas.Kitchen.Application.Tickets.Commands;
using MassTransit;
using MediatR;

namespace Comandas.Kitchen.Infrastructure.Messaging.Consumers;

/// <summary>
/// The kitchen subscribes to the Orders service's OrderConfirmed: a confirmed order becomes a ticket. The consumer
/// only translates the message into an Application command (duplicates: Inbox + the command's own check).
/// </summary>
internal sealed class OrderConfirmedConsumer(ISender sender) : IConsumer<OrderConfirmed>
{
    public Task Consume(ConsumeContext<OrderConfirmed> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var message = context.Message;

        return sender.Send(
            new CreateTicketForOrderCommand(
                message.OrderId,
                message.TableNumber,
                [.. message.Lines.Select(line => new TicketItemDto(line.MenuItemId, line.ItemName, line.Quantity))],
                message.ConfirmedAt),
            context.CancellationToken);
    }
}
