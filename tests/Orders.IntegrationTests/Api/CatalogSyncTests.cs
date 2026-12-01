using System.Net;
using System.Net.Http.Json;
using Comandas.Contracts.Menu;
using Comandas.Orders.Application.Orders;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Step 4.5 end to end inside Orders: Menu's events arrive on the bus, the consumers keep the local catalog in
/// sync, and what Menu created becomes orderable through the Orders API.
/// </summary>
public sealed class CatalogSyncTests(OrdersApiFixture api) : IClassFixture<OrdersApiFixture>
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MenuItemCreated_MakesTheItemOrderable()
    {
        var harness = api.Factory.Services.GetTestHarness();
        var client = api.Factory.CreateClient();
        var itemId = Guid.NewGuid();

        await harness.Bus.Publish(new MenuItemCreated(itemId, "Event paella", "Dish", 14.5m, "EUR", true, false, T0), Ct);
        await WaitUntilInCatalogAsync(itemId);

        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 81 }, Ct);
        var orderUrl = created.Headers.Location!.AbsolutePath; // Always set on a 201.
        var added = await client.PostAsJsonAsync($"{orderUrl}/items", new { menuItemId = itemId, quantity = 2 }, Ct);

        added.StatusCode.Should().Be(HttpStatusCode.OK);
        var order = await client.GetFromJsonAsync<OrderDto>(orderUrl, Ct);
        order!.Lines.Should().ContainSingle().Which.Should().BeEquivalentTo(new { ItemName = "Event paella", UnitPrice = 14.5m });
    }

    [Fact]
    public async Task PriceChanges_NewerIsApplied_LateOlderOneIsIgnored()
    {
        var harness = api.Factory.Services.GetTestHarness();
        var itemId = Guid.NewGuid();
        await harness.Bus.Publish(new MenuItemCreated(itemId, "Event soup", "Dish", 6m, "EUR", true, false, T0), Ct);
        await WaitUntilInCatalogAsync(itemId);

        await harness.Bus.Publish(new MenuItemPriceChanged(itemId, 7m, "EUR", T0.AddMinutes(2)), Ct);
        await WaitUntilAsync(async () => await PriceOfAsync(itemId) == 7m);
        await harness.Bus.Publish(new MenuItemPriceChanged(itemId, 6.5m, "EUR", T0.AddMinutes(1)), Ct); // arrives late
        await WaitUntilAsync(() => Task.FromResult(harness.Consumed.Select<MenuItemPriceChanged>(Ct)
            .Count(message => message.Context.Message.MenuItemId == itemId) == 2));

        (await PriceOfAsync(itemId)).Should().Be(7m, "a late, older price change must not overwrite a newer one");
    }

    [Fact]
    public async Task SameMessageDeliveredTwice_IsProcessedOnce()
    {
        var harness = api.Factory.Services.GetTestHarness();
        var itemId = Guid.NewGuid();
        var messageId = NewId.NextGuid();
        var message = new MenuItemCreated(itemId, "Event tapas", "Dish", 5m, "EUR", true, false, T0);

        // A broker can deliver a message more than once: same MessageId both times.
        await harness.Bus.Publish(message, context => context.MessageId = messageId, Ct);
        await harness.Bus.Publish(message, context => context.MessageId = messageId, Ct);
        await WaitUntilInCatalogAsync(itemId);
        await Task.Delay(TimeSpan.FromSeconds(2), Ct);

        await using var context = api.Database.CreateContext();
        var processed = await context.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [InboxState] WHERE [MessageId] = {messageId}")
            .SingleAsync(Ct);
        processed.Should().Be(1, "the Inbox records the message once and skips the duplicate");
        (await context.CatalogItems.CountAsync(item => item.Id == itemId, Ct)).Should().Be(1);
    }

    private async Task WaitUntilInCatalogAsync(Guid itemId) =>
        await WaitUntilAsync(async () =>
        {
            await using var context = api.Database.CreateContext();
            return await context.CatalogItems.AnyAsync(item => item.Id == itemId, Ct);
        });

    private async Task<decimal> PriceOfAsync(Guid itemId)
    {
        await using var context = api.Database.CreateContext();
        return (await context.CatalogItems.SingleAsync(item => item.Id == itemId, Ct)).Price.Amount;
    }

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
