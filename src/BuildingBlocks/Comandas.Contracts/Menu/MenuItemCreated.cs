namespace Comandas.Contracts.Menu;

/// <summary>
/// A dish or combo was added to the menu (published by Menu; Orders keeps a local, read-only copy).
/// A full snapshot: the consumer needs nothing else to sell the item.
/// </summary>
public sealed record MenuItemCreated(
    Guid MenuItemId,
    string Name,
    string Kind,
    decimal Price,
    string Currency,
    bool CanBeOrdered,
    bool IsTwoForOneEligible,
    DateTimeOffset OccurredAt);
