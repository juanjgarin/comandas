namespace Comandas.Contracts.Menu;

/// <summary>
/// The price of a menu item changed. Also published for every combo that contains a dish whose price changed,
/// because a combo's price is calculated from its components. <see cref="OccurredAt"/> lets a consumer ignore
/// a change older than the one it already applied (messages can arrive out of order).
/// </summary>
public sealed record MenuItemPriceChanged(Guid MenuItemId, decimal Price, string Currency, DateTimeOffset OccurredAt);
