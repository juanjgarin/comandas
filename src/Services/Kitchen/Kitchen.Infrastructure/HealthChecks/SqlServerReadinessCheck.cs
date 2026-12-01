using Comandas.Kitchen.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Comandas.Kitchen.Infrastructure.HealthChecks;

/// <summary>
/// Readiness: can this instance reach its database right now? Opens a connection and runs <c>SELECT 1</c>.
/// </summary>
/// <remarks>
/// A probe must answer within its own deadline. Cancelling the health check does NOT abort a SQL connection
/// attempt in progress, so with the default 15 s connect timeout an unreachable server kept the probe waiting
/// ~11 s (found in step 3.2). The probe therefore uses the app's connection string with a short connect
/// timeout of its own: the driver itself gives up in time.
/// </remarks>
internal sealed class SqlServerReadinessCheck(KitchenDbContext dbContext) : IHealthCheck
{
    private const int ProbeConnectTimeoutSeconds = 5;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connectionString = new SqlConnectionStringBuilder(dbContext.Database.GetConnectionString())
        {
            ConnectTimeout = ProbeConnectTimeoutSeconds,
        }.ConnectionString;

        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            await command.ExecuteScalarAsync(cancellationToken);

            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is SqlException or InvalidOperationException or OperationCanceledException)
        {
            // Unhealthy, not an error to rethrow: "the database is down" is exactly what this check reports.
            return HealthCheckResult.Unhealthy("SQL Server is not reachable.", exception);
        }
    }
}
