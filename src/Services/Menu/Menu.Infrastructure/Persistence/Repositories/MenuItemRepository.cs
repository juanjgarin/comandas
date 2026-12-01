using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Domain.MenuItems;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Menu.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IMenuItemRepository"/>. Loads TRACKED, because the Menu service changes
/// its items (prices, removals) and the Unit of Work saves what changed.
/// </summary>
/// <remarks>
/// Combos can be nested to any depth, and <c>Include</c> is not recursive. Instead, the whole menu (a few dozen
/// rows) is loaded in ONE query with every combo's components: tracked queries resolve identities, so a nested
/// combo is the same instance that already has its own components, and the Composite tree is complete at every level.
/// </remarks>
internal sealed class MenuItemRepository(MenuDbContext context) : IMenuItemRepository
{
    public async Task<MenuItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var menu = await GetAllAsync(cancellationToken);
        return menu.FirstOrDefault(item => item.Id == id);
    }

    public async Task<IReadOnlyList<MenuItem>> GetAllAsync(CancellationToken cancellationToken) =>
        await context.MenuItems
            .Include(item => ((Combo)item).Components) // include on a derived type (TPH): only combo rows have components
                .ThenInclude(component => component.Item)
            .AsSplitQuery() // one SQL query per collection instead of one wide JOIN
            .ToListAsync(cancellationToken);

    public void Add(MenuItem item) => context.MenuItems.Add(item);

    public void Remove(MenuItem item) => context.MenuItems.Remove(item);
}
