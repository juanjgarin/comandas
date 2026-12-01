using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.RemoveMenuItem;

/// <summary>Removes an item from the menu. Rejected while a combo still contains it.</summary>
public sealed record RemoveMenuItemCommand(Guid MenuItemId) : IRequest;
