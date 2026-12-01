using Comandas.Menu.Application.Abstractions;
using MediatR;

namespace Comandas.Menu.Application.MenuItems.Queries.GetMenu;

/// <summary>
/// Reads the menu tree through the repository and lets the domain calculate prices: a combo's price is recursive
/// (Composite), which SQL cannot calculate, so this query is not projected in SQL (same reason as in phase 2).
/// </summary>
public sealed class GetMenuQueryHandler(IMenuItemRepository menuItems) : IRequestHandler<GetMenuQuery, IReadOnlyList<MenuItemDto>>
{
    public async Task<IReadOnlyList<MenuItemDto>> Handle(GetMenuQuery request, CancellationToken cancellationToken)
    {
        var items = await menuItems.GetAllAsync(cancellationToken);

        return [.. items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Select(MenuItemDto.From)];
    }
}
