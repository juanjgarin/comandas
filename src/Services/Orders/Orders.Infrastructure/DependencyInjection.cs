using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Infrastructure.HealthChecks;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.Orders.Infrastructure.Persistence.Queries;
using Comandas.Orders.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.Infrastructure;

/// <summary>
/// Registers the Infrastructure implementations behind the Application interfaces.
/// This is where Dependency Inversion is "closed": IOrderRepository -> OrderRepository, etc.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        // No seeding: the catalog is filled by Menu's events (step 4.5), not by this service.
        services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<ICatalogRepository, CatalogItemRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        // Read side (CQRS): same DbContext and database, different access path (no tracking, projections).
        services.AddScoped<IOrderReadService, OrderReadService>();

        // Readiness: can the API reach its database? (See SqlServerReadinessCheck for why it has its own timeout.)
        services.AddHealthChecks().AddCheck<SqlServerReadinessCheck>("sqlserver", tags: [HealthCheckTags.Readiness]);

        return services;
    }

    /// <summary>
    /// Applies pending migrations and seeding on startup, waiting (with retries) for SQL Server to accept
    /// connections. See <see cref="StartupMigration"/>.
    /// </summary>
    public static Task ApplyMigrationsAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        StartupMigration.RunAsync(services, cancellationToken);
}
