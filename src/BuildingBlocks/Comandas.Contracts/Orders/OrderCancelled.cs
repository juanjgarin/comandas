namespace Comandas.Contracts.Orders;

/// <summary>An order was cancelled (published by Orders; Kitchen voids its pending ticket).</summary>
public sealed record OrderCancelled(Guid OrderId, DateTimeOffset CancelledAt);
