using Comandas.Menu.Domain.MenuItems;

namespace Comandas.Menu.Application.MenuItems;

/// <summary>A menu entry as shown to the waiter. <see cref="Kind"/> is "Dish" or "Combo".</summary>
public sealed record MenuItemDto(
    Guid Id,
    string Name,
    string Kind,
    decimal Price,
    string Currency,
    bool CanBeOrdered,
    bool IsTwoForOneEligible)
{
    public static MenuItemDto From(MenuItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var price = item.GetPrice(); // polymorphic: dish or combo (Composite), the caller does not care

        return new MenuItemDto(
            item.Id, item.Name, item.GetType().Name, price.Amount, price.Currency, item.CanBeOrdered, item.IsTwoForOneEligible);
    }
}
