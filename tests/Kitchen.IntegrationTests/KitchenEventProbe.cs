using System.Collections.Concurrent;
using Comandas.Contracts.Kitchen;
using MassTransit;

namespace Comandas.Kitchen.IntegrationTests;

/// <summary>Test-only subscriber to the kitchen's events (stands in for Orders); records what it received.</summary>
internal sealed class KitchenEventProbe : IConsumer<OrderPreparationStarted>, IConsumer<OrderReady>
{
    private static readonly ConcurrentQueue<object> ReceivedMessages = new();

    public static IReadOnlyCollection<object> Received => ReceivedMessages;

    public Task Consume(ConsumeContext<OrderPreparationStarted> context) => Record(context.Message);

    public Task Consume(ConsumeContext<OrderReady> context) => Record(context.Message);

    private static Task Record(object message)
    {
        ReceivedMessages.Enqueue(message);
        return Task.CompletedTask;
    }
}
