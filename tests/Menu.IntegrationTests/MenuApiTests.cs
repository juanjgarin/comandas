using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Comandas.Menu.IntegrationTests;

/// <summary>The Menu service end to end: its own database, its own rules, its own HTTP contract.</summary>
public sealed class MenuApiTests(MenuApiFixture api)
{
    private readonly HttpClient _client = api.Factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetMenu_ReturnsTheSeededMenuWithCalculatedComboPrices()
    {
        var menu = await GetMenuAsync();

        menu.Should().Contain(item => item.Kind == "Dish").And.Contain(item => item.Kind == "Combo");
        menu.Should().OnlyContain(item => item.Price > 0 && item.Currency == "EUR");
    }

    [Fact]
    public async Task CreateDishAndCombo_ThenChangeTheDishPrice_TheComboPriceFollows()
    {
        var burgerId = await CreateDishAsync("Test burger", 10m);
        var drinkId = await CreateDishAsync("Test drink", 2m);
        var comboResponse = await _client.PostAsJsonAsync("/api/menu/combos", new
        {
            name = "Test combo",
            discountPercentage = 10m,
            components = new[] { new { menuItemId = burgerId, quantity = 1 }, new { menuItemId = drinkId, quantity = 1 } },
        }, Ct);
        comboResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var comboId = await ReadIdAsync(comboResponse);
        (await PriceOfAsync(comboId)).Should().Be(10.80m, "(10 + 2) - 10%");

        var change = await _client.PutAsJsonAsync($"/api/menu/{burgerId}/price", new { price = 12m }, Ct);

        change.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await PriceOfAsync(burgerId)).Should().Be(12m);
        (await PriceOfAsync(comboId)).Should().Be(12.60m, "a combo's price is calculated from its components (Composite)");
    }

    [Fact]
    public async Task RemoveDishThatIsPartOfACombo_Returns409()
    {
        var dishId = await CreateDishAsync("Combo part", 5m);
        var otherId = await CreateDishAsync("Other part", 5m);
        await _client.PostAsJsonAsync("/api/menu/combos", new
        {
            name = "Guarding combo",
            discountPercentage = 0m,
            components = new[] { new { menuItemId = dishId, quantity = 1 }, new { menuItemId = otherId, quantity = 1 } },
        }, Ct);

        var response = await _client.DeleteAsync($"/api/menu/{dishId}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetMenuAsync()).Should().Contain(item => item.Id == dishId);
    }

    [Fact]
    public async Task RemoveFreeDish_DisappearsFromTheMenu()
    {
        var dishId = await CreateDishAsync("Short-lived dish", 4m);

        var response = await _client.DeleteAsync($"/api/menu/{dishId}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetMenuAsync()).Should().NotContain(item => item.Id == dishId);
    }

    [Fact]
    public async Task InvalidDish_Returns400WithFieldErrors()
    {
        var response = await _client.PostAsJsonAsync("/api/menu/dishes", new { name = "", price = -1m }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        errors.TryGetProperty("name", out _).Should().BeTrue();
        errors.TryGetProperty("price", out _).Should().BeTrue();
    }

    [Fact]
    public async Task ChangePriceOfAnUnknownItem_Returns404()
    {
        var response = await _client.PutAsJsonAsync($"/api/menu/{Guid.NewGuid()}/price", new { price = 3m }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Health_LiveAndReady()
    {
        (await _client.GetAsync("/health/live", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _client.GetAsync("/health/ready", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<Guid> CreateDishAsync(string name, decimal price)
    {
        var response = await _client.PostAsJsonAsync("/api/menu/dishes", new { name, price, isTwoForOneEligible = false }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return await ReadIdAsync(response);
    }

    private async Task<List<MenuEntry>> GetMenuAsync() =>
        (await _client.GetFromJsonAsync<List<MenuEntry>>("/api/menu", Ct))!; // The endpoint always returns a list.

    private async Task<decimal> PriceOfAsync(Guid id) => (await GetMenuAsync()).Single(item => item.Id == id).Price;

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response) => (await ReadJsonAsync(response)).GetProperty("id").GetGuid();

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return json.RootElement.Clone();
    }

    private sealed record MenuEntry(Guid Id, string Name, string Kind, decimal Price, string Currency);
}
