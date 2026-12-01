using Comandas.Contracts.Orders;
using MassTransit;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Test-only subscriber to the Orders events, standing in for the Kitchen service: it proves a message really reaches
/// a subscriber after leaving the Outbox (the harness records what each consumer received).
/// </summary>
internal sealed class OrderEventsProbe : IConsumer<OrderConfirmed>, IConsumer<OrderCancelled>
{
    public Task Consume(ConsumeContext<OrderConfirmed> context) => Task.CompletedTask;

    public Task Consume(ConsumeContext<OrderCancelled> context) => Task.CompletedTask;
}
