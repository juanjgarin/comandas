namespace Comandas.Orders.Domain.Orders.Events;

/// <summary>One confirmed line, as a snapshot: which item, under which name, how many.</summary>
public sealed record ConfirmedItem(Guid MenuItemId, string ItemName, int Quantity);
