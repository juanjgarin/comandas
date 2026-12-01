using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.CreateDish;

/// <summary>Adds a dish to the menu, priced in the menu's currency. Returns the new item's id.</summary>
public sealed record CreateDishCommand(string Name, decimal Price, bool IsTwoForOneEligible = false) : IRequest<Guid>;
