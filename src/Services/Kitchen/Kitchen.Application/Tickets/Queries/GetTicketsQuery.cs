using Comandas.Kitchen.Domain.Tickets;
using MediatR;

namespace Comandas.Kitchen.Application.Tickets.Queries;

/// <summary>The kitchen screen: tickets, optionally of one status (e.g. Pending), oldest first.</summary>
public sealed record GetTicketsQuery(TicketStatus? Status = null) : IRequest<IReadOnlyList<TicketDto>>;
