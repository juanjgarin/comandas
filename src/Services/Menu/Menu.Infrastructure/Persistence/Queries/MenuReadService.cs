using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Application.MenuItems;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Menu.Infrastructure.Persistence.Queries;

/// <summary>
/// Reads the menu from SQL Server without change tracking. Prices are calculated by the domain (a combo's price is
/// recursive, Composite), so the tree is loaded and mapped in memory instead of projected in SQL.
/// </summary>
internal sealed class MenuReadService(MenuDbContext context) : IMenuReadService
{
    public async Task<IReadOnlyList<MenuItemDto>> GetMenuAsync(CancellationToken cancellationToken)
    {
        var items = await context.MenuItems
            .AsNoTrackingWithIdentityResolution() // read-only, but nested combos must share their component instances
            .Include(item => ((Domain.MenuItems.Combo)item).Components)
                .ThenInclude(component => component.Item)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        return [.. items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Select(MenuItemDto.From)];
    }
}
