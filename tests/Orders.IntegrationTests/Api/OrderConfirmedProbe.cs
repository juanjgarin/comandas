using Comandas.Contracts.Orders;
using MassTransit;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Test-only subscriber to OrderConfirmed, standing in for the Kitchen service: it proves the message really reaches
/// a subscriber after leaving the Outbox (the harness records what each consumer received).
/// </summary>
internal sealed class OrderConfirmedProbe : IConsumer<OrderConfirmed>
{
    public Task Consume(ConsumeContext<OrderConfirmed> context) => Task.CompletedTask;
}
