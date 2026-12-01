using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Commands;

/// <summary>The cook starts the ticket. Announces OrderPreparationStarted.</summary>
public sealed record StartTicketPreparationCommand(Guid TicketId) : IRequest;
