using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using Polly.Timeout;

namespace Comandas.ServiceDefaults.SqlServer;

/// <summary>
/// Applies pending migrations on startup, waiting for SQL Server if it is not
/// accepting connections yet. Fine for development and this project; production systems usually apply
/// migrations in the deployment pipeline instead.
/// </summary>
/// <remarks>
/// <para>
/// In a distributed system the start order is not guaranteed: in Docker the API can be up seconds before SQL
/// Server accepts connections. Retry with exponential backoff (Polly): wait 1 s, 2 s, 4 s... capped at 10 s, with
/// jitter so several instances do not retry in lockstep, for at most <see cref="DatabaseStartupOptions.StartupTimeout"/>.
/// </para>
/// <para>
/// Every failure caused by a <see cref="SqlException"/> is retried, because during startup SQL Server reports "not ready yet" in
/// several ways (network errors, login failures while it recovers). The price: a real misconfiguration, such as a
/// wrong password, is also retried until the timeout, and then reported with its last error.
/// </para>
/// </remarks>
public static partial class StartupMigration
{
    /// <summary>Migrates <typeparamref name="TContext"/>'s database, waiting for SQL Server as described above.</summary>
    public static async Task MigrateDatabaseAsync<TContext>(this IServiceProvider services, CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);

        var timeout = services.GetRequiredService<IOptions<DatabaseStartupOptions>>().Value.StartupTimeout;
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(StartupMigration));

        // Strategies wrap each other in the order they are added: the timeout limits the WHOLE retry sequence.
        var pipeline = new ResiliencePipelineBuilder()
            .AddTimeout(timeout)
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<Exception>(exception => FindSqlException(exception) is not null),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromSeconds(1),
                MaxDelay = TimeSpan.FromSeconds(10),
                MaxRetryAttempts = int.MaxValue, // bounded by the timeout above, not by a count
                OnRetry = arguments =>
                {
                    // The SQL Server message says WHY (network, login, recovering...); EF's wrapper message does not.
                    var reason = arguments.Outcome.Exception is { } failure ? FindSqlException(failure)?.Message : null;
                    LogDatabaseNotReady(logger, arguments.AttemptNumber + 1, arguments.RetryDelay, reason);
                    return default;
                },
            })
            .Build();

        try
        {
            await pipeline.ExecuteAsync(
                async token =>
                {
                    // A fresh scope (DbContext and connection) per attempt.
                    await using var scope = services.CreateAsyncScope();
                    var context = scope.ServiceProvider.GetRequiredService<TContext>();
                    await context.Database.MigrateAsync(token);
                },
                cancellationToken);
        }
        catch (TimeoutRejectedException exception)
        {
            throw new InvalidOperationException(
                $"SQL Server did not become available within {timeout.TotalSeconds:0} s (setting '{DatabaseStartupOptions.SectionName}:StartupTimeout').",
                exception);
        }

        LogDatabaseReady(logger);
    }

    /// <summary>
    /// The <see cref="SqlException"/> that is the exception itself or anywhere in its inner chain, if any. EF Core
    /// wraps the errors it recognizes as transient (e.g. the connection reset that Docker's port proxy produces while
    /// SQL Server is still starting) in an <see cref="InvalidOperationException"/>; handling only a bare SqlException
    /// let that case crash the API (found running it for real; regression test in StartupResilienceTests).
    /// </summary>
    private static SqlException? FindSqlException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
            {
                return sqlException;
            }
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Database not ready (attempt {Attempt}); retrying in {RetryDelay}: {Reason}")]
    private static partial void LogDatabaseNotReady(ILogger logger, int attempt, TimeSpan retryDelay, string? reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database ready: migrations applied")]
    private static partial void LogDatabaseReady(ILogger logger);
}
