using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.ServiceDefaults.SqlServer;

public static class SqlServerHealthChecks
{
    /// <summary>Readiness: can this service reach its own database? (See SqlServerReadinessCheck for its timeout.)</summary>
    public static IHealthChecksBuilder AddSqlServerReadinessCheck<TContext>(this IHealthChecksBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddCheck<SqlServerReadinessCheck<TContext>>("sqlserver", tags: [HealthCheckTags.Readiness]);
    }
}
