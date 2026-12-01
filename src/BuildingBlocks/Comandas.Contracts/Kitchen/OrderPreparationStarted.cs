namespace Comandas.Contracts.Kitchen;

/// <summary>The kitchen started cooking an order (published by Kitchen, consumed by Orders).</summary>
public sealed record OrderPreparationStarted(Guid OrderId, DateTimeOffset StartedAt);
