using Comandas.Kitchen.Domain.Tickets;

namespace Comandas.Kitchen.Application.Abstractions;

public interface IKitchenTicketRepository
{
    Task<KitchenTicket?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken);

    Task<KitchenTicket?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken);

    void Add(KitchenTicket ticket);
}
