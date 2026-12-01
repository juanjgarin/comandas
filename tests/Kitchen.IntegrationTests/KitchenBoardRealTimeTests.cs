using System.Collections.Concurrent;
using Comandas.Contracts.Orders;
using Comandas.Kitchen.Application.Tickets;
using MassTransit.Testing;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Comandas.Kitchen.IntegrationTests;

/// <summary>
/// Step 5.1: a screen connected to the kitchen hub is PUSHED every ticket change (Observer over the network):
/// a confirmed order appears, and each state change replaces it, with no polling.
/// </summary>
public sealed class KitchenBoardRealTimeTests(KitchenApiFixture api) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
    private readonly ConcurrentQueue<TicketDto> _pushed = new();
    private HubConnection _screen = null!; // Set in InitializeAsync, before any test.

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        // The in-memory test server has no real sockets: long polling goes through its HTTP handler. The browser
        // uses WebSockets; the messages and the hub are the same.
        _screen = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Factory.Server.BaseAddress, "hubs/kitchen"), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => api.Factory.Server.CreateHandler();
            })
            .Build();
        _screen.On<TicketDto>("TicketChanged", _pushed.Enqueue);
        await _screen.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync() => await _screen.DisposeAsync();

    [Fact]
    public async Task ConfirmedOrder_IsPushedToTheScreen_AndSoIsEveryChange()
    {
        var orderId = Guid.NewGuid();
        var harness = api.Factory.Services.GetTestHarness();
        var client = api.Factory.CreateClient();

        await harness.Bus.Publish(new OrderConfirmed(orderId, 21, [new OrderConfirmedLine(Guid.NewGuid(), "Pizza", 1)], Now), Ct);
        var created = await WaitForPushAsync(orderId, "Pending");
        created.TableNumber.Should().Be(21);
        created.Items.Should().ContainSingle().Which.Name.Should().Be("Pizza");

        await client.PostAsync($"/api/kitchen/tickets/{created.Id}/start", content: null, Ct);
        await WaitForPushAsync(orderId, "InPreparation");

        await client.PostAsync($"/api/kitchen/tickets/{created.Id}/ready", content: null, Ct);
        (await WaitForPushAsync(orderId, "Ready")).ReadyAt.Should().NotBeNull();
    }

    [Fact]
    public async Task CancelledOrder_IsPushedAsCancelled()
    {
        var orderId = Guid.NewGuid();
        var harness = api.Factory.Services.GetTestHarness();
        await harness.Bus.Publish(new OrderConfirmed(orderId, 22, [new OrderConfirmedLine(Guid.NewGuid(), "Soup", 2)], Now), Ct);
        await WaitForPushAsync(orderId, "Pending");

        await harness.Bus.Publish(new OrderCancelled(orderId, Now.AddMinutes(1)), Ct);

        await WaitForPushAsync(orderId, "Cancelled");
    }

    private async Task<TicketDto> WaitForPushAsync(Guid orderId, string status)
    {
        for (var attempt = 0; attempt < 75; attempt++)
        {
            if (_pushed.FirstOrDefault(ticket => ticket.OrderId == orderId && ticket.Status == status) is { } ticket)
            {
                return ticket;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
        }

        throw new TimeoutException($"No {status} ticket for order {orderId} was pushed in 15 s.");
    }
}
