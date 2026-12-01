using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Infrastructure.Caching;
using Comandas.Menu.Infrastructure.HealthChecks;
using Comandas.Menu.Infrastructure.Persistence;
using Comandas.Menu.Infrastructure.Persistence.Queries;
using Comandas.Menu.Infrastructure.Persistence.Repositories;
using Comandas.Menu.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Comandas.Menu.Infrastructure;

/// <summary>Registers the Infrastructure implementations behind the Application interfaces.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, string? redisConfiguration = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<MenuDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IMenuItemRepository, MenuItemRepository>();

        // Cache (step 4.6): Redis when configured, an in-process cache otherwise (e.g. running without Redis).
        if (string.IsNullOrWhiteSpace(redisConfiguration))
        {
            services.AddDistributedMemoryCache();
        }
        else
        {
            services.AddStackExchangeRedisCache(options => options.Configuration = redisConfiguration);
        }

        // Decorators registered BY HAND (decision D10), so the pattern stays visible: each interface resolves to the
        // decorator, which receives the real implementation. Libraries such as Scrutor can do this with Decorate<>().
        services.AddScoped<EfUnitOfWork>();
        services.AddScoped<IUnitOfWork>(provider => new CacheInvalidatingUnitOfWork(
            provider.GetRequiredService<EfUnitOfWork>(),
            provider.GetRequiredService<IDistributedCache>(),
            provider.GetRequiredService<ILogger<CacheInvalidatingUnitOfWork>>()));

        services.AddScoped<MenuReadService>();
        services.AddScoped<IMenuReadService>(provider => new CachedMenuReadService(
            provider.GetRequiredService<MenuReadService>(),
            provider.GetRequiredService<IDistributedCache>(),
            provider.GetRequiredService<ILogger<CachedMenuReadService>>()));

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
