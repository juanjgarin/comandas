namespace Comandas.Contracts.Orders;

/// <summary>One line of a confirmed order, as the kitchen sees it: what and how many (no prices).</summary>
public sealed record OrderConfirmedLine(Guid MenuItemId, string ItemName, int Quantity);
