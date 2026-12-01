using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.MenuItems;
using Comandas.Menu.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Comandas.Menu.IntegrationTests;

/// <summary>
/// The two Decorators of step 4.6 in isolation: the wrapped object is a counting fake, the cache is in memory
/// (same <see cref="IDistributedCache"/> contract as Redis).
/// </summary>
public sealed class CachingDecoratorTests
{
    private readonly CountingMenuReader _reader = new();
    private readonly MemoryDistributedCache _cache = new(Options.Create(new MemoryDistributedCacheOptions()));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SecondRead_IsServedFromTheCache()
    {
        var cachedReader = new CachedMenuReadService(_reader, _cache, NullLogger<CachedMenuReadService>.Instance);

        var first = await cachedReader.GetMenuAsync(Ct);
        var second = await cachedReader.GetMenuAsync(Ct);

        _reader.Calls.Should().Be(1, "the second read never reached the database");
        second.Should().BeEquivalentTo(first);
    }

    [Fact]
    public async Task SavingAChange_InvalidatesTheCachedMenu()
    {
        var cachedReader = new CachedMenuReadService(_reader, _cache, NullLogger<CachedMenuReadService>.Instance);
        var unitOfWork = new CacheInvalidatingUnitOfWork(new NoOpUnitOfWork(), _cache, NullLogger<CacheInvalidatingUnitOfWork>.Instance);
        await cachedReader.GetMenuAsync(Ct);

        await unitOfWork.SaveChangesAsync(Ct);
        await cachedReader.GetMenuAsync(Ct);

        _reader.Calls.Should().Be(2, "after a save the menu is read from the database again");
    }

    [Fact]
    public async Task CacheDown_TheMenuIsStillServedFromTheDatabase()
    {
        var cachedReader = new CachedMenuReadService(_reader, new BrokenCache(), NullLogger<CachedMenuReadService>.Instance);

        var menu = await cachedReader.GetMenuAsync(Ct);

        menu.Should().ContainSingle("the cache is an optimization, not a dependency");
    }

    private sealed class CountingMenuReader : IMenuReadService
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<MenuItemDto>> GetMenuAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<MenuItemDto>>(
                [new MenuItemDto(Guid.NewGuid(), "Burger", "Dish", 10m, "EUR", CanBeOrdered: true, IsTwoForOneEligible: false)]);
        }
    }

    private sealed class NoOpUnitOfWork : IUnitOfWork
    {
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    /// <summary>A cache whose server is down: every call fails, like Redis unreachable.</summary>
    private sealed class BrokenCache : IDistributedCache
    {
        public byte[]? Get(string key) => throw new InvalidOperationException("cache down");

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => throw new InvalidOperationException("cache down");

        public void Refresh(string key) => throw new InvalidOperationException("cache down");

        public Task RefreshAsync(string key, CancellationToken token = default) => throw new InvalidOperationException("cache down");

        public void Remove(string key) => throw new InvalidOperationException("cache down");

        public Task RemoveAsync(string key, CancellationToken token = default) => throw new InvalidOperationException("cache down");

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw new InvalidOperationException("cache down");

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) =>
            throw new InvalidOperationException("cache down");
    }
}
