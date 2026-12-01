using Comandas.Orders.Application.Abstractions;
using MediatR;

namespace Comandas.Orders.Application.Menu.Queries.GetMenu;

/// <summary>
/// The documented exception to D5: the menu is NOT projected in SQL, because a combo's price and availability
/// are calculated by the domain, recursively (Composite pattern); SQL cannot run that. So the handler reads the
/// menu tree through <see cref="IMenuItemRepository"/>, which is already read-only and loads it without change
/// tracking, and lets the domain calculate.
/// </summary>
public sealed class GetMenuQueryHandler(IMenuItemRepository menuItems)
    : IRequestHandler<GetMenuQuery, IReadOnlyList<MenuItemDto>>
{
    public async Task<IReadOnlyList<MenuItemDto>> Handle(GetMenuQuery request, CancellationToken cancellationToken)
    {
        var items = await menuItems.GetAllAsync(cancellationToken);

        return
        [
            .. items
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Select(item =>
                {
                    var price = item.GetPrice(); // polymorphic: dish or combo, the handler does not care
                    return new MenuItemDto(
                        item.Id,
                        item.Name,
                        item.GetType().Name,
                        price.Amount,
                        price.Currency,
                        item.CanBeOrdered,
                        item.IsTwoForOneEligible);
                }),
        ];
    }
}
