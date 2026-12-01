using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Orders;
using Comandas.Orders.Domain.Catalog;
using Comandas.Orders.Domain.Orders;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// End to end over HTTP: the real API, the real pipeline and a real SQL Server. Each test checks what a client
/// actually sees: status codes, headers and JSON bodies (ProblemDetails for errors).
/// </summary>
/// <remarks>
/// The database is shared by the whole test run, so every test creates its own menu item and orders
/// (it never relies on the sample menu, which the seeder skips when items already exist).
/// </remarks>
public sealed class OrdersApiTests(OrdersApiFixture api) : IClassFixture<OrdersApiFixture>
{
    private const string ProblemJson = "application/problem+json";

    private readonly HttpClient _client = api.Factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HappyPath_OrderGoesFromCreatedToDelivered()
    {
        var burgerId = await CreateDishAsync("HTTP burger", 10m);

        // Create: 201 + Location pointing at the new order.
        var created = await _client.PostAsJsonAsync("/api/orders", new { tableNumber = 31 }, Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var orderUrl = created.Headers.Location!.ToString(); // Always set by CreatedAtAction on a 201.

        var addItem = await _client.PostAsJsonAsync($"{orderUrl}/items", new { menuItemId = burgerId, quantity = 2 }, Ct);
        addItem.StatusCode.Should().Be(HttpStatusCode.OK);

        var discount = await _client.PostAsJsonAsync($"{orderUrl}/discount", new { manualPercentage = 10 }, Ct);
        discount.StatusCode.Should().Be(HttpStatusCode.NoContent);

        foreach (var action in new[] { "confirm", "start-preparation", "mark-ready", "deliver" })
        {
            var transition = await _client.PostAsync($"{orderUrl}/{action}", content: null, Ct);
            transition.StatusCode.Should().Be(HttpStatusCode.NoContent, $"'{action}' is valid at this point");
        }

        var order = await _client.GetFromJsonAsync<OrderDto>(orderUrl, Ct);
        order!.Status.Should().Be("Delivered");
        order.TableNumber.Should().Be(31);
        order.Subtotal.Should().Be(20m);
        order.DiscountAmount.Should().BeGreaterThan(0m, "the best discount (at least the manual 10%) was applied");
        order.Total.Should().Be(order.Subtotal - order.DiscountAmount);
        order.Lines.Should().ContainSingle().Which.Quantity.Should().Be(2);
    }

    [Fact]
    public async Task GetOrders_FilteredByTableAndStatus_ReturnsOnlyMatches()
    {
        var dishId = await CreateDishAsync("HTTP soda", 2.50m);
        var confirmedUrl = await CreateOrderWithItemAsync(tableNumber: 32, dishId);
        await CreateOrderWithItemAsync(tableNumber: 32, dishId); // stays Created
        await _client.PostAsync($"{confirmedUrl}/confirm", content: null, Ct);

        var orders = await _client.GetFromJsonAsync<List<OrderDto>>("/api/orders?tableNumber=32&status=Confirmed", Ct);

        orders.Should().ContainSingle().Which.Status.Should().Be("Confirmed");
    }

    [Fact]
    public async Task InvalidTransition_Returns409ProblemDetails()
    {
        var created = await _client.PostAsJsonAsync("/api/orders", new { tableNumber = 33 }, Ct);
        var orderUrl = created.Headers.Location!.ToString(); // Always set on a 201.

        var response = await _client.PostAsync($"{orderUrl}/deliver", content: null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson); // Set on every response with a body.
        var problem = await ReadJsonAsync(response);
        problem.GetProperty("title").GetString().Should().Be("Business rule violated");
        problem.GetProperty("detail").GetString().Should().Contain("Created");
    }

    [Fact]
    public async Task InvalidInput_Returns400WithEveryFieldError()
    {
        var created = await _client.PostAsJsonAsync("/api/orders", new { tableNumber = 34 }, Ct);
        var orderUrl = created.Headers.Location!.ToString(); // Always set on a 201.

        // Missing menuItemId AND quantity out of range: both reported in one response.
        var response = await _client.PostAsJsonAsync($"{orderUrl}/items", new { quantity = 500 }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        errors.TryGetProperty("menuItemId", out _).Should().BeTrue();
        errors.TryGetProperty("quantity", out _).Should().BeTrue();
    }

    [Fact]
    public async Task UnknownOrder_Returns404ProblemDetails()
    {
        var response = await _client.GetAsync($"/api/orders/{Guid.NewGuid()}", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson); // Set on every response with a body.
    }

    [Fact]
    public async Task ConcurrentChange_Returns409AndKeepsTheFirstChange()
    {
        var dishId = await CreateDishAsync("HTTP fries", 3.50m);
        var orderUrl = await CreateOrderWithItemAsync(tableNumber: 35, dishId);
        var order = await _client.GetFromJsonAsync<OrderDto>(orderUrl, Ct);

        // An API whose repository lets "another waiter" confirm the order between our read and our save.
        await using var interfered = api.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IOrderRepository>(provider =>
                new InterferingOrderRepository(provider.GetRequiredService<OrdersDbContext>(), api.Database))));
        var client = interfered.CreateClient();

        // A line-only change: before step 2.12 this one slipped through and edited a confirmed order.
        var response = await client.PatchAsJsonAsync(
            $"{orderUrl}/items/{order!.Lines.Single().Id}", new { quantity = 3 }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadJsonAsync(response)).GetProperty("title").GetString().Should().Be("Concurrency conflict");
        var stored = await _client.GetFromJsonAsync<OrderDto>(orderUrl, Ct);
        stored!.Status.Should().Be("Confirmed", "the other waiter's change won");
        stored.Lines.Single().Quantity.Should().Be(1, "our stale edit was rejected, not silently applied");
    }

    private async Task<Guid> CreateDishAsync(string name, decimal price)
    {
        var dish = TestCatalog.Dish(name, Money.Of(price, "EUR"));
        await using var context = api.Database.CreateContext();
        context.CatalogItems.Add(dish);
        await context.SaveChangesAsync(Ct);
        return dish.Id;
    }

    private async Task<string> CreateOrderWithItemAsync(int tableNumber, Guid dishId)
    {
        var created = await _client.PostAsJsonAsync("/api/orders", new { tableNumber }, Ct);
        var orderUrl = created.Headers.Location!.ToString(); // Always set on a 201.
        var added = await _client.PostAsJsonAsync($"{orderUrl}/items", new { menuItemId = dishId, quantity = 1 }, Ct);
        added.EnsureSuccessStatusCode();
        return orderUrl;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return json.RootElement.Clone();
    }
}
