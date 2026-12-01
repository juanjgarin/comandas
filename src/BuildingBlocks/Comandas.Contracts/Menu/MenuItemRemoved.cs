namespace Comandas.Contracts.Menu;

/// <summary>A menu item was removed from the menu and can no longer be ordered.</summary>
public sealed record MenuItemRemoved(Guid MenuItemId, DateTimeOffset OccurredAt);
