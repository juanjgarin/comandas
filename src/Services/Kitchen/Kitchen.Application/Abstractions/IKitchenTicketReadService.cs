using Comandas.Kitchen.Application.Tickets;
using Comandas.Kitchen.Domain.Tickets;

namespace Comandas.Kitchen.Application.Abstractions;

/// <summary>Read side for the kitchen screen: tickets as DTOs, oldest first (no tracking, projected in SQL).</summary>
public interface IKitchenTicketReadService
{
    Task<IReadOnlyList<TicketDto>> GetTicketsAsync(TicketStatus? status, CancellationToken cancellationToken);

    Task<TicketDto?> GetTicketAsync(Guid ticketId, CancellationToken cancellationToken);
}
