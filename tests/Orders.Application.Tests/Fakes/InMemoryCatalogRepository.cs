using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Domain.Catalog;

namespace Comandas.Orders.Application.Tests.Fakes;

internal sealed class InMemoryCatalogRepository(params CatalogItem[] items) : ICatalogRepository
{
    private readonly List<CatalogItem> _items = [.. items];

    public IReadOnlyList<CatalogItem> All => _items;

    public Task<CatalogItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_items.Find(item => item.Id == id));

    public void Add(CatalogItem item) => _items.Add(item);

    public void Remove(CatalogItem item) => _items.Remove(item);
}
