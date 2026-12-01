using MediatR;

namespace Comandas.Menu.Application.MenuItems.Queries.GetMenu;

/// <summary>The whole menu (dishes and combos) with current prices and availability, sorted by name.</summary>
public sealed record GetMenuQuery : IRequest<IReadOnlyList<MenuItemDto>>;
