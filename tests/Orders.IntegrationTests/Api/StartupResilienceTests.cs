using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Comandas.Orders.Infrastructure;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.ServiceDefaults.SqlServer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Testcontainers.MsSql;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Step 3.3: the API survives starting before its database (as happens in Docker), and gives up with a clear
/// error when the database never appears. Each test uses its own SQL Server address, never the shared one.
/// </summary>
public sealed class StartupResilienceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ApiStartedBeforeTheDatabase_WaitsForItAndBecomesReady()
    {
        // The database's address is decided BEFORE the database exists: a free port, bound later by the container.
        var port = GetFreePort();
        await using var database = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
            .WithLabel(TestcontainersConfiguration.ContainerLabel, "true")
            .WithPortBinding(port, MsSqlBuilder.MsSqlPort)
            .Build();
        await using var factory = new OrdersApiFactory(ConnectionStringFor(port, "OrdersStartupTests"));

        // Start the API first. Its startup migration finds no database and keeps retrying. Like Docker's port
        // proxy before SQL Server is ready, the port accepts connections and drops them: EF Core reports that as a
        // transient failure WRAPPED in an InvalidOperationException (regression: that crashed the API once).
        Task<HttpClient> startingApi;
        await using (var notReadyYet = NotReadyServer.Start(port))
        {
            startingApi = Task.Run(factory.CreateClient, Ct);
            await Task.Delay(TimeSpan.FromSeconds(3), Ct);
            startingApi.IsCompleted.Should().BeFalse("without a database the API must wait, not crash");
            notReadyYet.DroppedConnections.Should().BeGreaterThan(0, "the API must have tried the not-ready port");
        }

        // The database arrives late; the API finishes starting on its own.
        await database.StartAsync(Ct);
        var client = await startingApi.WaitAsync(TimeSpan.FromMinutes(2), Ct);

        var ready = await client.GetAsync("/health/ready", Ct);
        ready.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DatabaseNeverAppears_GivesUpAfterTheTimeoutWithAClearError()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(ConnectionStringFor(GetFreePort(), "Nowhere")); // nothing listens on that port
        services.AddSingleton(Options.Create(new DatabaseStartupOptions { StartupTimeout = TimeSpan.FromSeconds(3) }));
        await using var provider = services.BuildServiceProvider();
        var stopwatch = Stopwatch.StartNew();

        var act = () => provider.MigrateDatabaseAsync<OrdersDbContext>(Ct);

        (await act.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("SQL Server did not become available within 3 s*");
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(15), "the retries are bounded by time, not endless");
    }

    private static string ConnectionStringFor(int port, string database) =>
        $"Server=127.0.0.1,{port};Database={database};User Id=sa;Password={MsSqlBuilder.DefaultPassword};"
        + "TrustServerCertificate=True;Connect Timeout=2";

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>A port that accepts TCP connections and immediately resets them: "listening, but not ready".</summary>
    private sealed class NotReadyServer : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly Task _acceptLoop;
        private int _droppedConnections;

        private NotReadyServer(int port)
        {
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Start();
            _acceptLoop = AcceptAndDropAsync();
        }

        public int DroppedConnections => Volatile.Read(ref _droppedConnections);

        public static NotReadyServer Start(int port) => new(port);

        public async ValueTask DisposeAsync()
        {
            _listener.Stop(); // frees the port for the real database; ends the accept loop
            await _acceptLoop;
        }

        private async Task AcceptAndDropAsync()
        {
            try
            {
                while (true)
                {
                    using var socket = await _listener.AcceptSocketAsync();
                    socket.LingerState = new LingerOption(enable: true, seconds: 0); // close with a reset, like a refused handshake
                    Interlocked.Increment(ref _droppedConnections);
                }
            }
            catch (SocketException)
            {
                // Listener stopped.
            }
            catch (ObjectDisposedException)
            {
                // Listener stopped.
            }
        }
    }
}
