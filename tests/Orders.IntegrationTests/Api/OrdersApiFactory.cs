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
        builder.ConfigureTestServices(services => services.AddMassTransitTestHarness());
    }
}
