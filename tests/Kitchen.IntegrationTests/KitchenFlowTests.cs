using System.Net;
using System.Net.Http.Json;
using Comandas.Contracts.Kitchen;
using Comandas.Contracts.Orders;
using MassTransit;
using MassTransit.Testing;

namespace Comandas.Kitchen.IntegrationTests;

/// <summary>
/// Step 4.7 end to end: an OrderConfirmed from Orders opens a kitchen ticket (once), and the kitchen's work is
/// announced back through the Outbox.
/// </summary>
public sealed class KitchenFlowTests(KitchenApiFixture api)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
    private readonly HttpClient _client = api.Factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ITestHarness Harness => api.Factory.Services.GetTestHarness();

    [Fact]
    public async Task OrderConfirmed_OpensAPendingTicket()
    {
        var orderId = Guid.NewGuid();

        await Harness.Bus.Publish(Confirmed(orderId, table: 7), Ct);

        var ticket = await WaitForTicketAsync(orderId);
        ticket.Status.Should().Be("Pending");
        ticket.TableNumber.Should().Be(7);
        ticket.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Burger", Quantity = 2 });
    }

    [Fact]
    public async Task SameOrderConfirmedTwice_OpensOneTicket()
    {
        var orderId = Guid.NewGuid();
        var messageId = NewId.NextGuid();

        // Redelivered (same MessageId) and re-published (new MessageId): both must end in one ticket.
        await Harness.Bus.Publish(Confirmed(orderId, table: 8), context => context.MessageId = messageId, Ct);
        await Harness.Bus.Publish(Confirmed(orderId, table: 8), context => context.MessageId = messageId, Ct);
        await Harness.Bus.Publish(Confirmed(orderId, table: 8), Ct);
        await WaitForTicketAsync(orderId);
        await Task.Delay(TimeSpan.FromSeconds(2), Ct);

        (await GetTicketsAsync()).Count(ticket => ticket.OrderId == orderId).Should().Be(1);
    }

    [Fact]
    public async Task SameOrderConfirmedConcurrently_OpensOneTicketWithoutFaults()
    {
        var orderId = Guid.NewGuid();

        // Re-published copies (new MessageIds) processed AT THE SAME TIME: both pass the "exists?" check and one hits
        // the unique index. Step 4.12: the retry re-runs it, the check now sees the ticket, and nothing is faulted.
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Harness.Bus.Publish(Confirmed(orderId, table: 13), Ct)));
        await WaitForTicketAsync(orderId);
        await Task.Delay(TimeSpan.FromSeconds(5), Ct);

        (await GetTicketsAsync()).Count(ticket => ticket.OrderId == orderId).Should().Be(1);
        Harness.Published.Select<Fault<OrderConfirmed>>(Ct).Should()
            .NotContain(fault => fault.Context.Message.Message.OrderId == orderId, "a duplicate is not an error");
    }

    [Fact]
    public async Task StartAndReady_AnnounceOrderPreparationStartedAndOrderReady()
    {
        var orderId = Guid.NewGuid();
        await Harness.Bus.Publish(Confirmed(orderId, table: 9), Ct);
        var ticket = await WaitForTicketAsync(orderId);

        (await _client.PostAsync($"/api/kitchen/tickets/{ticket.Id}/start", content: null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.PostAsync($"/api/kitchen/tickets/{ticket.Id}/ready", content: null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await WaitUntilAsync(() => KitchenEventProbe.Received.OfType<OrderPreparationStarted>().Any(message => message.OrderId == orderId)
            && KitchenEventProbe.Received.OfType<OrderReady>().Any(message => message.OrderId == orderId && message.TableNumber == 9));
        (await GetTicketsAsync()).Single(t => t.Id == ticket.Id).Status.Should().Be("Ready");
    }

    [Fact]
    public async Task ReadyBeforeStarting_Returns409()
    {
        var orderId = Guid.NewGuid();
        await Harness.Bus.Publish(Confirmed(orderId, table: 10), Ct);
        var ticket = await WaitForTicketAsync(orderId);

        var response = await _client.PostAsync($"/api/kitchen/tickets/{ticket.Id}/ready", content: null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task OrderCancelled_CancelsThePendingTicket()
    {
        var orderId = Guid.NewGuid();
        await Harness.Bus.Publish(Confirmed(orderId, table: 11), Ct);
        var ticket = await WaitForTicketAsync(orderId);

        await Harness.Bus.Publish(new OrderCancelled(orderId, Now.AddMinutes(2)), Ct);

        await WaitUntilAsync(() => GetTicketsAsync().GetAwaiter().GetResult().Single(t => t.Id == ticket.Id).Status == "Cancelled");
        var start = await _client.PostAsync($"/api/kitchen/tickets/{ticket.Id}/start", content: null, Ct);
        start.StatusCode.Should().Be(HttpStatusCode.Conflict, "a cancelled ticket is not cooked");
    }

    [Fact]
    public async Task OrderCancelled_AfterReady_KeepsTheTicketReadyWithoutFailing()
    {
        var orderId = Guid.NewGuid();
        await Harness.Bus.Publish(Confirmed(orderId, table: 12), Ct);
        var ticket = await WaitForTicketAsync(orderId);
        await _client.PostAsync($"/api/kitchen/tickets/{ticket.Id}/start", content: null, Ct);
        await _client.PostAsync($"/api/kitchen/tickets/{ticket.Id}/ready", content: null, Ct);

        await Harness.Bus.Publish(new OrderCancelled(orderId, Now.AddMinutes(20)), Ct);

        await WaitUntilAsync(() => Harness.Consumed.Select<OrderCancelled>(Ct).Any(message => message.Context.Message.OrderId == orderId));
        Harness.Consumed.Select<OrderCancelled>(Ct).Single(message => message.Context.Message.OrderId == orderId)
            .Exception.Should().BeNull("the food exists: it is logged for a person, not retried as an error");
        (await GetTicketsAsync()).Single(t => t.Id == ticket.Id).Status.Should().Be("Ready");
    }

    [Fact]
    public async Task OrderCancelled_ForAnOrderTheKitchenNeverSaw_IsIgnored()
    {
        var orderId = Guid.NewGuid();

        await Harness.Bus.Publish(new OrderCancelled(orderId, Now), Ct);

        await WaitUntilAsync(() => Harness.Consumed.Select<OrderCancelled>(Ct).Any(message => message.Context.Message.OrderId == orderId));
        Harness.Consumed.Select<OrderCancelled>(Ct).Single(message => message.Context.Message.OrderId == orderId)
            .Exception.Should().BeNull();
        (await GetTicketsAsync()).Should().NotContain(t => t.OrderId == orderId);
    }

    [Fact]
    public async Task UnknownTicket_Returns404()
    {
        var response = await _client.PostAsync($"/api/kitchen/tickets/{Guid.NewGuid()}/start", content: null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static OrderConfirmed Confirmed(Guid orderId, int table) =>
        new(orderId, table, [new OrderConfirmedLine(Guid.NewGuid(), "Burger", 2)], Now);

    private async Task<List<Ticket>> GetTicketsAsync() =>
        (await _client.GetFromJsonAsync<List<Ticket>>("/api/kitchen/tickets", Ct))!; // The endpoint always returns a list.

    private async Task<Ticket> WaitForTicketAsync(Guid orderId)
    {
        Ticket? found = null;
        await WaitUntilAsync(() =>
        {
            found = GetTicketsAsync().GetAwaiter().GetResult().FirstOrDefault(ticket => ticket.OrderId == orderId);
            return found is not null;
        });
        return found!; // WaitUntilAsync returned, so it was found.
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 75; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
        }

        throw new TimeoutException("The expected state was not reached in 15 s.");
    }

    private sealed record Ticket(Guid Id, Guid OrderId, int TableNumber, string Status, List<TicketItem> Items);

    private sealed record TicketItem(Guid MenuItemId, string Name, int Quantity);
}
