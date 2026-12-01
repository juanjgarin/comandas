using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Application.Tickets;
using Comandas.Kitchen.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Kitchen.Infrastructure.Persistence.Queries;

/// <summary>No tracking, projected to DTOs in SQL (same read-side approach as Orders, D5).</summary>
internal sealed class KitchenTicketReadService(KitchenDbContext context) : IKitchenTicketReadService
{
    public async Task<IReadOnlyList<TicketDto>> GetTicketsAsync(TicketStatus? status, CancellationToken cancellationToken)
    {
        var tickets = context.Tickets.AsNoTracking();
        if (status is { } wanted)
        {
            tickets = tickets.Where(ticket => ticket.Status == wanted);
        }

        return await tickets
            .OrderBy(ticket => ticket.ReceivedAt)
            .Select(ticket => new TicketDto(
                ticket.Id,
                ticket.OrderId,
                ticket.TableNumber,
                ticket.Status.ToString(),
                ticket.ReceivedAt,
                ticket.StartedAt,
                ticket.ReadyAt,
                ticket.CancelledAt,
                ticket.Items.Select(item => new TicketItemDto(item.MenuItemId, item.Name, item.Quantity)).ToList()))
            .ToListAsync(cancellationToken);
    }
}
