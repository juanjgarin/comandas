using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Commands;

/// <summary>The ticket is ready at the pass. Announces OrderReady.</summary>
public sealed record MarkTicketReadyCommand(Guid TicketId) : IRequest;
