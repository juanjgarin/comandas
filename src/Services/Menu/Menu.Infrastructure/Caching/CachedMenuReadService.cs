using System.Text.Json;
using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.MenuItems;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Comandas.Menu.Infrastructure.Caching;

/// <summary>
/// Decorator pattern: same interface as the reader it wraps (<see cref="IMenuReadService"/>), plus caching. Neither the
/// query handler nor the EF reader changed to get it (Open/Closed); it is added purely by composition in DI.
/// </summary>
/// <remarks>
/// <para>Cache-aside: look in Redis; on a miss, read from SQL Server, store the result with a TTL, return it.
/// Writes invalidate the entry (<see cref="CacheInvalidatingUnitOfWork"/>); the TTL is the safety net.</para>
/// <para>The cache is an optimization, not a dependency: if Redis fails, the menu is read from SQL Server and the
/// API keeps working.</para>
/// </remarks>
internal sealed partial class CachedMenuReadService(
    IMenuReadService inner,
    IDistributedCache cache,
    ILogger<CachedMenuReadService> logger) : IMenuReadService
{
    public const string MenuCacheKey = "menu:v1";
    private static readonly TimeSpan TimeToLive = TimeSpan.FromMinutes(10);

    public async Task<IReadOnlyList<MenuItemDto>> GetMenuAsync(CancellationToken cancellationToken)
    {
        var cached = await TryGetAsync(cancellationToken);
        if (cached is not null)
        {
            LogCacheHit(logger, MenuCacheKey);
            return cached;
        }

        LogCacheMiss(logger, MenuCacheKey);
        var menu = await inner.GetMenuAsync(cancellationToken);
        await TrySetAsync(menu, cancellationToken);
        return menu;
    }

    private async Task<IReadOnlyList<MenuItemDto>?> TryGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await cache.GetAsync(MenuCacheKey, cancellationToken);
            return bytes is null ? null : JsonSerializer.Deserialize<List<MenuItemDto>>(bytes);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCacheUnavailable(logger, exception);
            return null;
        }
    }

    private async Task TrySetAsync(IReadOnlyList<MenuItemDto> menu, CancellationToken cancellationToken)
    {
        try
        {
            await cache.SetAsync(
                MenuCacheKey,
                JsonSerializer.SerializeToUtf8Bytes(menu),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeToLive },
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCacheUnavailable(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Menu served from cache ({CacheKey})")]
    private static partial void LogCacheHit(ILogger logger, string cacheKey);

    [LoggerMessage(Level = LogLevel.Information, Message = "Menu not in cache ({CacheKey}): read from the database")]
    private static partial void LogCacheMiss(ILogger logger, string cacheKey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cache unavailable; serving the menu from the database")]
    private static partial void LogCacheUnavailable(ILogger logger, Exception exception);
}
