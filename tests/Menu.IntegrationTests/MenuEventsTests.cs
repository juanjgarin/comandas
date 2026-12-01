using System.Net.Http.Json;
using System.Text.Json;
using Comandas.Contracts.Menu;

namespace Comandas.Menu.IntegrationTests;

/// <summary>
/// Step 4.5, Menu's side: every change to the menu is announced through the Outbox, so other services (Orders'
/// catalog) stay in sync. A dish's price change is also announced for every combo that contains it.
/// </summary>
public sealed class MenuEventsTests(MenuApiFixture api)
{
    private readonly HttpClient _client = api.Factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SeededMenu_IsAnnounced()
    {
        // The seeder publishes MenuItemCreated for every sample item, so Orders learns the sample menu too.
        await WaitUntilAsync(() => Received<MenuItemCreated>().Any(message => message.Name == "Burger menu"));
    }

    [Fact]
    public async Task CreateDish_PublishesMenuItemCreated()
    {
        var id = await CreateDishAsync("Announced dish", 8m);

        await WaitUntilAsync(() => Received<MenuItemCreated>().Any(message =>
            message.MenuItemId == id && message.Price == 8m && message.Kind == "Dish"));
    }

    [Fact]
    public async Task ChangeDishPrice_AnnouncesTheDishAndEveryComboThatContainsIt()
    {
        var dishId = await CreateDishAsync("Priced dish", 10m);
        var sideId = await CreateDishAsync("Priced side", 2m);
        var comboResponse = await _client.PostAsJsonAsync("/api/menu/combos", new
        {
            name = "Priced combo",
            discountPercentage = 0m,
            components = new[] { new { menuItemId = dishId, quantity = 1 }, new { menuItemId = sideId, quantity = 1 } },
        }, Ct);
        var comboId = await ReadIdAsync(comboResponse);

        await _client.PutAsJsonAsync($"/api/menu/{dishId}/price", new { price = 11m }, Ct);

        await WaitUntilAsync(() => PriceAnnounced(dishId, 11m) && PriceAnnounced(comboId, 13m));
        Received<MenuItemPriceChanged>().Should()
            .NotContain(message => message.MenuItemId == sideId, "the side's price did not change");
    }

    [Fact]
    public async Task RemoveDish_PublishesMenuItemRemoved()
    {
        var id = await CreateDishAsync("Removed dish", 3m);

        await _client.DeleteAsync($"/api/menu/{id}", Ct);

        await WaitUntilAsync(() => Received<MenuItemRemoved>().Any(message => message.MenuItemId == id));
    }

    private static bool PriceAnnounced(Guid id, decimal price) =>
        Received<MenuItemPriceChanged>().Any(message => message.MenuItemId == id && message.Price == price);

    private static IEnumerable<T> Received<T>() => MenuEventProbe.Received.OfType<T>();

    private async Task<Guid> CreateDishAsync(string name, decimal price) =>
        await ReadIdAsync(await _client.PostAsJsonAsync("/api/menu/dishes", new { name, price, isTwoForOneEligible = false }, Ct));

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return json.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Messages leave through the Outbox delivery service (every second), so the test waits for them.</summary>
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

        throw new TimeoutException("The expected message was not delivered in 15 s.");
    }
}
