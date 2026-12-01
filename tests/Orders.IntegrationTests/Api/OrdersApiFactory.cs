using Comandas.Orders.Infrastructure.Messaging;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// The REAL Orders API (same Program.cs, same pipeline, same DI) hosted in memory and pointed at the
/// Testcontainers SQL Server. Requests go through routing, JSON, validation, handlers, EF Core and back.
/// </summary>
/// <remarks>
/// Messaging is the one swap: MassTransit's test harness replaces RabbitMQ with an in-memory bus, so tests need no
/// broker and can assert what was published (<see cref="ITestHarness"/>).
/// </remarks>
public sealed class OrdersApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Not "Development": User Secrets (the developer's own database) must not be loaded in tests.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:OrdersDb", connectionString);
        // The registrations Program.cs made (consumers, Inbox callback) stay in the container and apply to the in-memory
        // bus. The harness re-registers the scoped publish endpoint, so only the Outbox is applied again; applying the
        // whole ConfigureOrdersBus again would nest the Inbox filter twice (found in step 4.5).
        // Messages leave through the Outbox delivery service (polling every second), so the harness waits longer.
        builder.ConfigureTestServices(services => services.AddMassTransitTestHarness(bus =>
        {
            bus.AddOrdersOutbox();
            bus.AddConsumer<OrderConfirmedProbe>(); // a subscriber, like Kitchen will be
            bus.SetTestTimeouts(testTimeout: TimeSpan.FromSeconds(30), testInactivityTimeout: TimeSpan.FromSeconds(5));
        }));
    }
}
