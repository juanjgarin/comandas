using Comandas.Contracts.Orders;
using Comandas.Kitchen.Application.Tickets.Commands;
using MassTransit;
using MediatR;

namespace Comandas.Kitchen.Infrastructure.Messaging.Consumers;

/// <summary>Queue "kitchen-order-cancelled": Orders' cancellation becomes the kitchen's compensating command.</summary>
internal sealed class OrderCancelledConsumer(ISender sender) : IConsumer<OrderCancelled>
{
    public Task Consume(ConsumeContext<OrderCancelled> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return sender.Send(new CancelTicketForOrderCommand(context.Message.OrderId, context.Message.CancelledAt), context.CancellationToken);
    }
}
