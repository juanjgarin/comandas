namespace Comandas.Contracts.Kitchen;

/// <summary>An order is ready at the pass (published by Kitchen; consumed by Orders and Notifications).</summary>
public sealed record OrderReady(Guid OrderId, int TableNumber, DateTimeOffset ReadyAt);
