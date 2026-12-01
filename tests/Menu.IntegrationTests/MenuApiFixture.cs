using Comandas.Menu.Infrastructure.Messaging;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Comandas.Menu.IntegrationTests.MenuApiFixture))]

namespace Comandas.Menu.IntegrationTests;

/// <summary>
/// One SQL Server container and one running Menu API for the whole test run. The API applies its own migrations
/// and seeds the sample menu on startup, as it does in production.
/// </summary>
public sealed class MenuApiFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithLabel(TestcontainersConfiguration.ContainerLabel, "true")
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!; // Set in InitializeAsync, before any test.

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        var connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "MenuTests",
        }.ConnectionString;

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:MenuDb", connectionString);
            builder.UseSetting("ConnectionStrings:Redis", string.Empty); // in-process cache: no Redis in tests

            // In-memory bus instead of RabbitMQ; the Outbox is re-applied because the harness replaces the scoped
            // publish endpoint (same reason as in Orders' tests). The probe plays the role of the Orders service.
            builder.ConfigureTestServices(services => services.AddMassTransitTestHarness(bus =>
            {
                bus.AddMenuOutbox();
                bus.AddConsumer<MenuEventProbe>();
            }));
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _container.DisposeAsync();
    }
}
