using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.ChangeDishPrice;

/// <summary>Sets a new price on a dish. Combos that contain it change price too (their price is calculated).</summary>
public sealed record ChangeDishPriceCommand(Guid MenuItemId, decimal Price) : IRequest;
