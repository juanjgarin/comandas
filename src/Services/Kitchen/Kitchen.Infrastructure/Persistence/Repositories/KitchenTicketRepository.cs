using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Comandas.Kitchen.Infrastructure.Persistence.Repositories;

internal sealed class KitchenTicketRepository(KitchenDbContext context) : IKitchenTicketRepository
{
    public Task<KitchenTicket?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken) =>
        context.Tickets.FirstOrDefaultAsync(ticket => ticket.Id == ticketId, cancellationToken);

    public Task<KitchenTicket?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken) =>
        context.Tickets.FirstOrDefaultAsync(ticket => ticket.OrderId == orderId, cancellationToken);

    public Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        context.Tickets.AnyAsync(ticket => ticket.OrderId == orderId, cancellationToken);

    public void Add(KitchenTicket ticket) => context.Tickets.Add(ticket);
}
