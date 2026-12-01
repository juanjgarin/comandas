using Comandas.Contracts.Menu;
using Comandas.Menu.Domain.MenuItems;

namespace Comandas.Menu.Application.MenuItems;

/// <summary>Builds the integration events Menu publishes about its items (one place for the mapping).</summary>
public static class MenuItemEvents
{
    public static MenuItemCreated Created(MenuItem item, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(item);
        var dto = MenuItemDto.From(item);

        return new MenuItemCreated(
            dto.Id, dto.Name, dto.Kind, dto.Price, dto.Currency, dto.CanBeOrdered, dto.IsTwoForOneEligible, occurredAt);
    }
}
