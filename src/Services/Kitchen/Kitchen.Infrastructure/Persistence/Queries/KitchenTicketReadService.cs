using System.Linq.Expressions;
using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Application.Tickets;
using Comandas.Kitchen.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Kitchen.Infrastructure.Persistence.Queries;

/// <summary>No tracking, projected to DTOs in SQL (same read-side approach as Orders, D5).</summary>
internal sealed class KitchenTicketReadService(KitchenDbContext context) : IKitchenTicketReadService
{
    // One projection for both queries, so the board's list and a single pushed ticket always have the same shape.
    private static readonly Expression<Func<KitchenTicket, TicketDto>> ToDto = ticket => new TicketDto(
        ticket.Id,
        ticket.OrderId,
        ticket.TableNumber,
        ticket.Status.ToString(),
        ticket.ReceivedAt,
        ticket.StartedAt,
        ticket.ReadyAt,
        ticket.CancelledAt,
        ticket.Items.Select(item => new TicketItemDto(item.MenuItemId, item.Name, item.Quantity)).ToList());

    public async Task<IReadOnlyList<TicketDto>> GetTicketsAsync(TicketStatus? status, CancellationToken cancellationToken)
    {
        var tickets = context.Tickets.AsNoTracking();
        if (status is { } wanted)
        {
            tickets = tickets.Where(ticket => ticket.Status == wanted);
        }

        return await tickets.OrderBy(ticket => ticket.ReceivedAt).Select(ToDto).ToListAsync(cancellationToken);
    }

    public Task<TicketDto?> GetTicketAsync(Guid ticketId, CancellationToken cancellationToken) =>
        context.Tickets.AsNoTracking()
            .Where(ticket => ticket.Id == ticketId)
            .Select(ToDto)
            .Cast<TicketDto?>()
            .FirstOrDefaultAsync(cancellationToken);
}
