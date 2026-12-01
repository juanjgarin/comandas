using System.Net;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Liveness vs readiness against a database that really goes down. Uses its OWN SQL Server container, because
/// stopping the shared one would break every other test running in parallel.
/// </summary>
public sealed class HealthCheckTests : IAsyncLifetime
{
    private readonly MsSqlContainer _database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithLabel(TestcontainersConfiguration.ContainerLabel, "true")
        .Build();

    private OrdersApiFactory? _factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync(Ct);

        // Default connect timeout (15 s) on purpose, like a real connection string: the probe must not depend on it.
        var connectionString = new SqlConnectionStringBuilder(_database.GetConnectionString())
        {
            InitialCatalog = "OrdersHealthTests",
        }.ConnectionString;

        _factory = new OrdersApiFactory(connectionString); // the API migrates this new database on startup
    }

    [Fact]
    public async Task Readiness_FollowsTheDatabase_LivenessDoesNot()
    {
        var client = _factory!.CreateClient(); // Created in InitializeAsync.

        // Database up: alive and ready.
        (await GetAsync(client, "/health/live")).Should().Be((HttpStatusCode.OK, "Healthy"));
        (await GetAsync(client, "/health/ready")).Should().Be((HttpStatusCode.OK, "Healthy"));

        await _database.StopAsync(Ct);

        // Database down: not ready (send no traffic), but still alive (do NOT restart: it would not help).
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        (await GetAsync(client, "/health/ready")).Should().Be((HttpStatusCode.ServiceUnavailable, "Unhealthy"));
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(8),
            "a probe answers within its own deadline (regression: it used to wait for the 15 s connect timeout)");
        (await GetAsync(client, "/health/live")).Should().Be((HttpStatusCode.OK, "Healthy"));
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _database.DisposeAsync();
    }

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path, Ct);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Ct));
    }
}
