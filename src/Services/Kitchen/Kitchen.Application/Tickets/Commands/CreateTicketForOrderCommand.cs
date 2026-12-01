using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Commands;

/// <summary>A confirmed order arrived (OrderConfirmed): open its kitchen ticket. Idempotent: one ticket per order.</summary>
public sealed record CreateTicketForOrderCommand(
    Guid OrderId,
    int TableNumber,
    IReadOnlyList<TicketItemDto> Items,
    DateTimeOffset ConfirmedAt) : IRequest;
