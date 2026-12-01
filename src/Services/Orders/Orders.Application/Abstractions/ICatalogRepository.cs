using Comandas.Orders.Domain.Catalog;

namespace Comandas.Orders.Application.Abstractions;

/// <summary>Orders' local copy of the menu (fed by Menu's integration events, step 4.5).</summary>
public interface ICatalogRepository
{
    Task<CatalogItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(CatalogItem item);

    void Remove(CatalogItem item);
}
