namespace Comandas.Kitchen.Application.Tickets;

/// <summary>A ticket as the kitchen screen shows it.</summary>
public sealed record TicketDto(
    Guid Id,
    Guid OrderId,
    int TableNumber,
    string Status,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? ReadyAt,
    DateTimeOffset? CancelledAt,
    IReadOnlyList<TicketItemDto> Items);

public sealed record TicketItemDto(Guid MenuItemId, string Name, int Quantity);
