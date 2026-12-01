using System.Collections.Concurrent;
using Comandas.Contracts.Menu;
using MassTransit;

namespace Comandas.Menu.IntegrationTests;

/// <summary>
/// Test-only subscriber to Menu's events, standing in for the Orders service: receiving a message proves it left
/// the Outbox and reached a subscriber.
/// </summary>
/// <remarks>
/// It keeps what it received in its own collection, which tests can poll without blocking. The harness's
/// <c>Consumed.Select</c> waits for the bus to be idle, which never happens while other test classes keep it busy.
/// </remarks>
internal sealed class MenuEventProbe : IConsumer<MenuItemCreated>, IConsumer<MenuItemPriceChanged>, IConsumer<MenuItemRemoved>
{
    private static readonly ConcurrentQueue<object> ReceivedMessages = new();

    public static IReadOnlyCollection<object> Received => ReceivedMessages;

    public Task Consume(ConsumeContext<MenuItemCreated> context) => Record(context.Message);

    public Task Consume(ConsumeContext<MenuItemPriceChanged> context) => Record(context.Message);

    public Task Consume(ConsumeContext<MenuItemRemoved> context) => Record(context.Message);

    private static Task Record(object message)
    {
        ReceivedMessages.Enqueue(message);
        return Task.CompletedTask;
    }
}
