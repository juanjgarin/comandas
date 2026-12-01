using System.Net.Http.Json;
using Comandas.Contracts.Kitchen;
using Comandas.Orders.Application.Orders;
using Comandas.SharedKernel.ValueObjects;
using MassTransit;
using MassTransit.Testing;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Step 4.8 end to end inside Orders: the kitchen's events arrive on the bus and move the order forward, with
/// nobody calling the Orders API (choreography). Duplicates and out-of-order delivery end in the same state.
/// </summary>
public sealed class KitchenProgressTests(OrdersApiFixture api) : IClassFixture<OrdersApiFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 21, 0, 0, TimeSpan.Zero);
    private readonly HttpClient _client = api.Factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ITestHarness Harness => api.Factory.Services.GetTestHarness();

    [Fact]
    public async Task KitchenEvents_MoveTheOrderToInPreparationAndThenReady()
    {
        var (orderId, orderUrl) = await ConfirmedOrderAsync(table: 91);

        await Harness.Bus.Publish(new OrderPreparationStarted(orderId, Now), Ct);
        await WaitForStatusAsync(orderUrl, "InPreparation");

        await Harness.Bus.Publish(new OrderReady(orderId, 91, Now.AddMinutes(10)), Ct);
        await WaitForStatusAsync(orderUrl, "Ready");
    }

    [Fact]
    public async Task ReadyBeforeStarted_AndRepeatedReports_EndInReady()
    {
        var (orderId, orderUrl) = await ConfirmedOrderAsync(table: 92);

        // "ready" overtakes "started", then both are re-published with new message ids (the Inbox cannot catch these).
        await Harness.Bus.Publish(new OrderReady(orderId, 92, Now.AddMinutes(10)), Ct);
        await WaitForStatusAsync(orderUrl, "Ready");
        await Harness.Bus.Publish(new OrderPreparationStarted(orderId, Now), Ct);
        await Harness.Bus.Publish(new OrderReady(orderId, 92, Now.AddMinutes(10)), Ct);
        await WaitUntilAsync(() => Task.FromResult(
            Harness.Consumed.Select<OrderReady>(Ct).Count(message => message.Context.Message.OrderId == orderId) == 2));

        (await GetOrderAsync(orderUrl)).Status.Should().Be("Ready", "late and repeated reports must not move the order back or fail");
        Harness.Consumed.Select<OrderReady>(Ct).Where(message => message.Context.Message.OrderId == orderId)
            .Should().OnlyContain(message => message.Exception == null, "an already applied fact is not an error");
    }

    private async Task<(Guid OrderId, string OrderUrl)> ConfirmedOrderAsync(int table)
    {
        var dish = TestCatalog.Dish("Kitchen burger", Money.Of(9m, "EUR"));
        await using (var context = api.Database.CreateContext())
        {
            context.CatalogItems.Add(dish);
            await context.SaveChangesAsync(Ct);
        }

        var created = await _client.PostAsJsonAsync("/api/orders", new { tableNumber = table }, Ct);
        var orderUrl = created.Headers.Location!.AbsolutePath; // Always set on a 201.
        (await _client.PostAsJsonAsync($"{orderUrl}/items", new { menuItemId = dish.Id, quantity = 1 }, Ct)).EnsureSuccessStatusCode();
        (await _client.PostAsync($"{orderUrl}/confirm", content: null, Ct)).EnsureSuccessStatusCode();
        return ((await GetOrderAsync(orderUrl)).Id, orderUrl);
    }

    private async Task<OrderDto> GetOrderAsync(string orderUrl) =>
        (await _client.GetFromJsonAsync<OrderDto>(orderUrl, Ct))!; // An existing order always has a body.

    private async Task WaitForStatusAsync(string orderUrl, string status) =>
        await WaitUntilAsync(async () => (await GetOrderAsync(orderUrl)).Status == status);

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        for (var attempt = 0; attempt < 75; attempt++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
        }

        throw new TimeoutException("The expected state was not reached in 15 s.");
    }
}
