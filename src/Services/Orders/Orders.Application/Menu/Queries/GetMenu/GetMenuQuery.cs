using MediatR;

namespace Comandas.Orders.Application.Menu.Queries.GetMenu;

/// <summary>The whole menu (dishes and combos) with current prices and availability.</summary>
public sealed record GetMenuQuery : IRequest<IReadOnlyList<MenuItemDto>>;
