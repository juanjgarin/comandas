using Comandas.Menu.Application.MenuItems;

namespace Comandas.Menu.Application.Abstractions;

/// <summary>
/// Read side of the menu: the whole menu as DTOs, prices already calculated. The read the waiters' screens repeat
/// constantly, so Infrastructure serves it through a Redis cache (Decorator, step 4.6).
/// </summary>
public interface IMenuReadService
{
    Task<IReadOnlyList<MenuItemDto>> GetMenuAsync(CancellationToken cancellationToken);
}
