using Comandas.Contracts.Kitchen;
using Comandas.Orders.Application.Orders.Commands.RecordKitchenStarted;
using MassTransit;
using MediatR;

namespace Comandas.Orders.Infrastructure.Messaging.Consumers;

/// <summary>Choreography (step 4.8): the kitchen's fact becomes an Orders command; no one orchestrates the flow.</summary>
internal sealed class OrderPreparationStartedConsumer(ISender sender) : IConsumer<OrderPreparationStarted>
{
    public Task Consume(ConsumeContext<OrderPreparationStarted> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return sender.Send(new RecordKitchenStartedCommand(context.Message.OrderId), context.CancellationToken);
    }
}
