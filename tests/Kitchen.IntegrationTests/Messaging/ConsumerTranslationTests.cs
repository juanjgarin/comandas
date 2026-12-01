using Comandas.Contracts.Orders;
using Comandas.Kitchen.Application.Tickets;
using Comandas.Kitchen.Application.Tickets.Commands;
using Comandas.Kitchen.Infrastructure.Messaging.Consumers;
using MassTransit;
using MassTransit.Testing;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Kitchen.IntegrationTests.Messaging;

/// <summary>Step 4.12: each Kitchen consumer alone on the in-memory harness, MediatR replaced by a recorder.</summary>
public sealed class ConsumerTranslationTests : IAsyncLifetime
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
    private readonly RecordingSender _sender = new();
    private ServiceProvider _provider = null!; // Set in InitializeAsync, before any test.
    private ITestHarness _harness = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _provider = new ServiceCollection()
            .AddSingleton<ISender>(_sender)
            .AddMassTransitTestHarness(bus =>
            {
                bus.AddConsumer<OrderConfirmedConsumer>();
                bus.AddConsumer<OrderCancelledConsumer>();
            })
            .BuildServiceProvider(validateScopes: true);
        _harness = _provider.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async ValueTask DisposeAsync() => await _provider.DisposeAsync();

    [Fact]
    public async Task OrderConfirmed_BecomesCreateTicketForOrder_WithEveryLine()
    {
        var orderId = Guid.NewGuid();
        var burger = Guid.NewGuid();
        var salad = Guid.NewGuid();

        await _harness.Bus.Publish(
            new OrderConfirmed(orderId, 7, [new OrderConfirmedLine(burger, "Burger", 2), new OrderConfirmedLine(salad, "Salad", 1)], At), Ct);
        (await _harness.Consumed.Any<OrderConfirmed>(Ct)).Should().BeTrue();

        var command = _sender.Sent.Should().ContainSingle().Which.Should().BeOfType<CreateTicketForOrderCommand>().Subject;
        command.Should().BeEquivalentTo(new
        {
            OrderId = orderId,
            TableNumber = 7,
            ConfirmedAt = At,
            Items = new[] { new TicketItemDto(burger, "Burger", 2), new TicketItemDto(salad, "Salad", 1) },
        });
    }

    [Fact]
    public async Task OrderCancelled_BecomesCancelTicketForOrder()
    {
        var orderId = Guid.NewGuid();

        await _harness.Bus.Publish(new OrderCancelled(orderId, At), Ct);
        (await _harness.Consumed.Any<OrderCancelled>(Ct)).Should().BeTrue();

        _sender.Sent.Should().ContainSingle().Which.Should().Be(new CancelTicketForOrderCommand(orderId, At));
    }
}
