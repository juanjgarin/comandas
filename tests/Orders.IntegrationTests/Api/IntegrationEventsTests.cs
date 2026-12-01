using System.Net;
using System.Net.Http.Json;
using Comandas.Contracts.Orders;
using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Domain.Catalog;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.SharedKernel.ValueObjects;
using MassTransit.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Over HTTP, through the real pipeline: confirming an order publishes the OrderConfirmed integration event.
/// The test harness stands in for RabbitMQ and records what was published.
/// </summary>
public sealed class IntegrationEventsTests(OrdersApiFixture api) : IClassFixture<OrdersApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ConfirmOrder_PublishesOrderConfirmedWithItsLines()
    {
        var harness = api.Factory.Services.GetTestHarness();
        var client = api.Factory.CreateClient();
        var dish = TestCatalog.Dish("Event burger", Money.Of(10m, "EUR"));
        await using (var context = api.Database.CreateContext())
        {
            context.CatalogItems.Add(dish);
            await context.SaveChangesAsync(Ct);
        }

        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 61 }, Ct);
        var orderUrl = created.Headers.Location!.AbsolutePath; // Always set on a 201.
        var orderId = Guid.Parse(orderUrl.Split('/')[^1]);
        await client.PostAsJsonAsync($"{orderUrl}/items", new { menuItemId = dish.Id, quantity = 3 }, Ct);

        var confirm = await client.PostAsync($"{orderUrl}/confirm", content: null, Ct);
        confirm.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var published = await WaitForDeliveredAsync(harness, orderId);
        published.Should().NotBeNull("the Outbox delivers the message to the bus shortly after the commit");
        published!.TableNumber.Should().Be(61);
        published.Lines.Should().Equal(new OrderConfirmedLine(dish.Id, "Event burger", 3));
    }

    [Fact]
    public async Task ConfirmationRolledBack_ItsOutboxMessageIsNeverDelivered()
    {
        // Outbox atomicity: the message is written to the Outbox BEFORE the save, in the same transaction. Here the save
        // fails (another waiter confirmed the order in between: 409), so the message must vanish with the change.
        var dish = TestCatalog.Dish("Atomic burger", Money.Of(10m, "EUR"));
        await using (var context = api.Database.CreateContext())
        {
            context.CatalogItems.Add(dish);
            await context.SaveChangesAsync(Ct);
        }

        var client = api.Factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 63 }, Ct);
        var orderUrl = created.Headers.Location!.AbsolutePath; // Always set on a 201.
        var orderId = Guid.Parse(orderUrl.Split('/')[^1]);
        await client.PostAsJsonAsync($"{orderUrl}/items", new { menuItemId = dish.Id, quantity = 1 }, Ct);

        await using var interfered = api.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IOrderRepository>(provider =>
                new InterferingOrderRepository(provider.GetRequiredService<OrdersDbContext>(), api.Database))));
        var response = await interfered.CreateClient().PostAsync($"{orderUrl}/confirm", content: null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct); // several Outbox delivery cycles (1 s each)
        Delivered(interfered.Services.GetTestHarness(), orderId).Should().BeNull();
        await using var check = api.Database.CreateContext();
        var pending = await check.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [OutboxMessage] WHERE [Body] LIKE {"%" + orderId + "%"}")
            .SingleAsync(Ct);
        pending.Should().Be(0, "the Outbox row was rolled back with the order");
    }

    [Fact]
    public async Task CancelOrder_PublishesOrderCancelled()
    {
        var harness = api.Factory.Services.GetTestHarness();
        var client = api.Factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 63 }, Ct);
        var orderId = Guid.Parse(created.Headers.Location!.AbsolutePath.Split('/')[^1]); // Always set on a 201.

        var cancel = await client.PostAsync($"/api/orders/{orderId}/cancel", content: null, Ct);

        cancel.StatusCode.Should().Be(HttpStatusCode.NoContent);
        for (var attempt = 0; attempt < 75 && !CancelledDelivered(); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
        }

        CancelledDelivered().Should().BeTrue("the kitchen must learn about the cancellation (step 4.9)");

        bool CancelledDelivered() =>
            harness.Consumed.Select<OrderCancelled>(Ct).Any(message => message.Context.Message.OrderId == orderId);
    }

    [Fact]
    public async Task OrderNotConfirmed_PublishesNothing()
    {
        var harness = api.Factory.Services.GetTestHarness();
        var client = api.Factory.CreateClient();

        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 62 }, Ct);
        var orderId = Guid.Parse(created.Headers.Location!.AbsolutePath.Split('/')[^1]); // Always set on a 201.
        await client.PostAsync($"/api/orders/{orderId}/confirm", content: null, Ct); // rejected: no lines (409)

        await Task.Delay(TimeSpan.FromSeconds(3), Ct); // several Outbox delivery cycles
        Delivered(harness, orderId).Should().BeNull("a rejected confirmation announces nothing");
    }

    /// <summary>
    /// Messages leave through the Outbox delivery service (it polls the table every second), not at the moment of the
    /// request, so the test waits for them explicitly instead of relying on the harness's inactivity detection.
    /// </summary>
    private static async Task<OrderConfirmed?> WaitForDeliveredAsync(ITestHarness harness, Guid orderId)
    {
        for (var attempt = 0; attempt < 75; attempt++)
        {
            if (Delivered(harness, orderId) is { } message)
            {
                return message;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
        }

        return null;
    }

    /// <summary>
    /// "Delivered" = received by a subscriber (the test's <see cref="OrderEventsProbe"/>). The Outbox delivery service
    /// forwards the stored, already-serialized message to the transport, which the harness's publish/send observers do
    /// not record; what a consumer received is the end-to-end proof anyway.
    /// </summary>
    private static OrderConfirmed? Delivered(ITestHarness harness, Guid orderId) =>
        harness.Consumed.Select<OrderConfirmed>(Ct)
            .Select(message => message.Context.Message)
            .FirstOrDefault(message => message.OrderId == orderId);
}
