namespace Comandas.Contracts.Orders;

/// <summary>
/// An order was confirmed and must be prepared (published by Orders, consumed by Kitchen).
/// Carries everything the kitchen needs, so it never has to call the Orders service back.
/// </summary>
public sealed record OrderConfirmed(
    Guid OrderId,
    int TableNumber,
    IReadOnlyList<OrderConfirmedLine> Lines,
    DateTimeOffset ConfirmedAt);
