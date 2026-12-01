using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Orders.Infrastructure.Persistence.Repositories;

/// <summary>EF Core implementation of <see cref="ICatalogRepository"/> (tracked: the sync consumers change items).</summary>
internal sealed class CatalogItemRepository(OrdersDbContext context) : ICatalogRepository
{
    public Task<CatalogItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.CatalogItems.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public void Add(CatalogItem item) => context.CatalogItems.Add(item);

    public void Remove(CatalogItem item) => context.CatalogItems.Remove(item);
}
