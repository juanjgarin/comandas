using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Comandas.Gateway.Tests;

/// <summary>
/// Step 4.10: each path prefix reaches the service that owns it, unchanged (path, query, method), and nothing else
/// gets through. The routes are the real ones from appsettings.json; only the service addresses are replaced.
/// </summary>
public sealed class GatewayRoutingTests : IAsyncLifetime
{
    private EchoService _menu = null!; // Set in InitializeAsync, before any test.
    private EchoService _orders = null!;
    private EchoService _kitchen = null!;
    private WebApplicationFactory<Program> _gateway = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _menu = await EchoService.StartAsync("menu");
        _orders = await EchoService.StartAsync("orders");
        _kitchen = await EchoService.StartAsync("kitchen");

        // The same keys compose sets through environment variables (ReverseProxy__Clusters__menu__...).
        _gateway = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ReverseProxy:Clusters:menu:Destinations:menu-api:Address", _menu.Address)
            .UseSetting("ReverseProxy:Clusters:orders:Destinations:orders-api:Address", _orders.Address)
            .UseSetting("ReverseProxy:Clusters:kitchen:Destinations:kitchen-api:Address", _kitchen.Address));
    }

    public async ValueTask DisposeAsync()
    {
        await _gateway.DisposeAsync();
        await _menu.DisposeAsync();
        await _orders.DisposeAsync();
        await _kitchen.DisposeAsync();
    }

    [Theory]
    [InlineData("/api/menu", "menu GET /api/menu")]
    [InlineData("/api/orders?status=Confirmed", "orders GET /api/orders?status=Confirmed")]
    [InlineData("/api/orders/0193a7d2-0000-7000-8000-000000000001", "orders GET /api/orders/0193a7d2-0000-7000-8000-000000000001")]
    [InlineData("/api/kitchen/tickets", "kitchen GET /api/kitchen/tickets")]
    [InlineData("/hubs/kitchen/negotiate?negotiateVersion=1", "kitchen GET /hubs/kitchen/negotiate?negotiateVersion=1")] // SignalR (step 5.1)
    public async Task Get_IsForwardedToTheOwningService(string path, string expected)
    {
        var client = _gateway.CreateClient();

        var body = await client.GetStringAsync(path, Ct);

        body.Should().Be(expected);
    }

    [Fact]
    public async Task Post_KeepsTheMethodAndPath()
    {
        var client = _gateway.CreateClient();

        var response = await client.PostAsync("/api/kitchen/tickets/abc/start", content: null, Ct);

        (await response.Content.ReadAsStringAsync(Ct)).Should().Be("kitchen POST /api/kitchen/tickets/abc/start");
    }

    [Theory]
    [InlineData("/api/payments")]
    [InlineData("/api/menus")] // a prefix match must respect segment boundaries
    [InlineData("/swagger")]
    public async Task UnknownPath_Returns404WithoutReachingAnyService(string path)
    {
        var client = _gateway.CreateClient();

        var response = await client.GetAsync(path, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthEndpoints_AreHealthy(string path)
    {
        var response = await _gateway.CreateClient().GetAsync(path, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
