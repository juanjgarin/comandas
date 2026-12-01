using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Infrastructure.HealthChecks;
using Comandas.Menu.Infrastructure.Persistence;
using Comandas.Menu.Infrastructure.Persistence.Repositories;
using Comandas.Menu.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Menu.Infrastructure;

/// <summary>Registers the Infrastructure implementations behind the Application interfaces.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<MenuDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IMenuItemRepository, MenuItemRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        // Readiness: can the API reach its own database? (Same probe as Orders, with its own connect timeout.)
        services.AddHealthChecks().AddCheck<SqlServerReadinessCheck>("sqlserver", tags: [HealthCheckTags.Readiness]);

        return services;
    }

    /// <summary>
    /// Applies pending migrations on startup, waiting (with retries) for SQL Server, then seeds the sample menu
    /// (announcing every item, see <see cref="MenuSeeder"/>).
    /// </summary>
    public static async Task ApplyMigrationsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await StartupMigration.RunAsync(services, cancellationToken);
        await MenuSeeder.SeedAsync(services, cancellationToken);
    }
}
