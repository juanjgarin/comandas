using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Commands;

/// <summary>The order was cancelled in Orders (from <c>OrderCancelled</c>): void its ticket, if there is anything to void.</summary>
public sealed record CancelTicketForOrderCommand(Guid OrderId, DateTimeOffset CancelledAt) : IRequest;
