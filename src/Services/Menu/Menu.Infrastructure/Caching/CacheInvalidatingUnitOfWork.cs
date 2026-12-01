using Comandas.Menu.Application.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Comandas.Menu.Infrastructure.Caching;

/// <summary>
/// A second Decorator, around the Unit of Work: after any successful save, the cached menu is removed, so the next
/// read rebuilds it from the database. Command handlers keep calling <see cref="IUnitOfWork"/> unaware of the cache.
/// </summary>
internal sealed partial class CacheInvalidatingUnitOfWork(
    IUnitOfWork inner,
    IDistributedCache cache,
    ILogger<CacheInvalidatingUnitOfWork> logger) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await inner.SaveChangesAsync(cancellationToken);

        try
        {
            await cache.RemoveAsync(CachedMenuReadService.MenuCacheKey, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The change is saved; a stale cached menu lives at most until its TTL expires.
            LogInvalidationFailed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not invalidate the cached menu; it expires with its TTL")]
    private static partial void LogInvalidationFailed(ILogger logger, Exception exception);
}
