using System.Net.Http.Json;
using Comandas.Contracts.Orders;
using Comandas.Orders.Domain.Menu;
using Comandas.SharedKernel.ValueObjects;
using MassTransit.Testing;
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
        var dish = Dish.Create("Event burger", Money.Of(10m, "EUR"));
        await using (var context = api.Database.CreateContext())
        {
            context.MenuItems.Add(dish);
            await context.SaveChangesAsync(Ct);
        }

        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 61 }, Ct);
        var orderUrl = created.Headers.Location!.AbsolutePath; // Always set on a 201.
        var orderId = Guid.Parse(orderUrl.Split('/')[^1]);
        await client.PostAsJsonAsync($"{orderUrl}/items", new { menuItemId = dish.Id, quantity = 3 }, Ct);

        await client.PostAsync($"{orderUrl}/confirm", content: null, Ct);

        (await harness.Published.Any<OrderConfirmed>(message => message.Context.Message.OrderId == orderId, Ct))
            .Should().BeTrue();
        var published = harness.Published.Select<OrderConfirmed>(Ct)
            .Single(message => message.Context.Message.OrderId == orderId).Context.Message;
        published.TableNumber.Should().Be(61);
        published.Lines.Should().Equal(new OrderConfirmedLine(dish.Id, "Event burger", 3));
    }

    [Fact]
    public async Task OrderNotConfirmed_PublishesNothing()
    {
        var harness = api.Factory.Services.GetTestHarness();
        var client = api.Factory.CreateClient();

        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 62 }, Ct);
        var orderId = Guid.Parse(created.Headers.Location!.AbsolutePath.Split('/')[^1]); // Always set on a 201.
        await client.PostAsync($"/api/orders/{orderId}/confirm", content: null, Ct); // rejected: no lines (409)

        harness.Published.Select<OrderConfirmed>(Ct).Should()
            .NotContain(message => message.Context.Message.OrderId == orderId, "a rejected confirmation announces nothing");
    }
}
