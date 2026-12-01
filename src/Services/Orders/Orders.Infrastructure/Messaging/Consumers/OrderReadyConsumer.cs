using Comandas.Contracts.Kitchen;
using Comandas.Orders.Application.Orders.Commands.RecordKitchenReady;
using MassTransit;
using MediatR;

namespace Comandas.Orders.Infrastructure.Messaging.Consumers;

internal sealed class OrderReadyConsumer(ISender sender) : IConsumer<OrderReady>
{
    public Task Consume(ConsumeContext<OrderReady> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return sender.Send(new RecordKitchenReadyCommand(context.Message.OrderId), context.CancellationToken);
    }
}
