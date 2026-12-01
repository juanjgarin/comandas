using Comandas.Kitchen.Infrastructure.Messaging;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Comandas.Kitchen.IntegrationTests.KitchenApiFixture))]

namespace Comandas.Kitchen.IntegrationTests;

/// <summary>One SQL Server container and one running Kitchen API (in-memory bus) for the whole test run.</summary>
public sealed class KitchenApiFixture : IAsyncLifetime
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
            InitialCatalog = "KitchenTests",
        }.ConnectionString;

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:KitchenDb", connectionString);

            // The consumer and the Inbox come from Program.cs; only the Outbox is re-applied (see Orders' tests).
            // The probe plays the role of the Orders service, subscribed to the kitchen's events.
            builder.ConfigureTestServices(services => services.AddMassTransitTestHarness(bus =>
            {
                bus.AddKitchenOutbox();
                bus.AddConsumer<KitchenEventProbe>();
            }));
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _container.DisposeAsync();
    }
}
