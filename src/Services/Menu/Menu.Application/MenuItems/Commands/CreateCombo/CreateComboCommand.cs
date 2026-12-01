using MediatR;

namespace Comandas.Menu.Application.MenuItems.Commands.CreateCombo;

/// <summary>Adds a combo made of existing menu items (which can be combos too). Returns the new item's id.</summary>
public sealed record CreateComboCommand(string Name, decimal DiscountPercentage, IReadOnlyList<ComboComponentInput> Components)
    : IRequest<Guid>;

/// <summary>One component of a new combo: an existing menu item and how many units of it.</summary>
public sealed record ComboComponentInput(Guid MenuItemId, int Quantity);
