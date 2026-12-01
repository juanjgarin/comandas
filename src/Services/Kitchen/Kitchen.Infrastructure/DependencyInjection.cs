using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Infrastructure.HealthChecks;
using Comandas.Kitchen.Infrastructure.Persistence;
using Comandas.Kitchen.Infrastructure.Persistence.Queries;
using Comandas.Kitchen.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Kitchen.Infrastructure;

/// <summary>Registers the Infrastructure implementations behind the Application interfaces.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<KitchenDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IKitchenTicketRepository, KitchenTicketRepository>();
        services.AddScoped<IKitchenTicketReadService, KitchenTicketReadService>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        services.AddHealthChecks().AddCheck<SqlServerReadinessCheck>("sqlserver", tags: [HealthCheckTags.Readiness]);
        return services;
    }

    /// <summary>Applies pending migrations on startup, waiting (with retries) for SQL Server.</summary>
    public static Task ApplyMigrationsAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        StartupMigration.RunAsync(services, cancellationToken);
}
