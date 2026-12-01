using Comandas.SharedKernel.Domain;

namespace Comandas.Kitchen.Domain.Tickets;

/// <summary>
/// The kitchen's view of an order (aggregate root of the Kitchen bounded context): what to cook for which table,
/// and how far it is. Born from the Orders service's OrderConfirmed event; one ticket per order.
/// </summary>
/// <remarks>
/// A small, explicit state machine (Pending → InPreparation → Ready, and Cancelled from either of the first two). The order's richer lifecycle stays in Orders;
/// the kitchen only models what the kitchen does. Different context, different model.
/// </remarks>
public sealed class KitchenTicket : AggregateRoot<Guid>
{
    private readonly List<TicketItem> _items = [];

    private KitchenTicket(Guid id, Guid orderId, int tableNumber, DateTimeOffset receivedAt)
        : base(id)
    {
        OrderId = orderId;
        TableNumber = tableNumber;
        ReceivedAt = receivedAt;
        Status = TicketStatus.Pending;
    }

    // Parameterless constructor for EF Core materialization only.
    private KitchenTicket()
    {
    }

    /// <summary>The order this ticket comes from (Orders' id). Unique: one ticket per order.</summary>
    public Guid OrderId { get; private set; }

    public int TableNumber { get; private set; }

    public TicketStatus Status { get; private set; }

    public IReadOnlyCollection<TicketItem> Items => _items.AsReadOnly();

    public DateTimeOffset ReceivedAt { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? ReadyAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public static KitchenTicket Create(Guid orderId, int tableNumber, IReadOnlyCollection<TicketItem> items, DateTimeOffset receivedAt)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0)
        {
            throw new DomainException("A kitchen ticket needs at least one item.");
        }

        var ticket = new KitchenTicket(Guid.CreateVersion7(), orderId, tableNumber, receivedAt);
        ticket._items.AddRange(items);
        return ticket;
    }

    public void StartPreparation(DateTimeOffset now)
    {
        EnsureStatus(TicketStatus.Pending, "start");
        Status = TicketStatus.InPreparation;
        StartedAt = now;
    }

    public void MarkReady(DateTimeOffset now)
    {
        EnsureStatus(TicketStatus.InPreparation, "mark as ready");
        Status = TicketStatus.Ready;
        ReadyAt = now;
    }

    /// <summary>
    /// Compensation for a cancelled order (step 4.9): stop working on it. Allowed while the food is not ready yet;
    /// cancelling again changes nothing (the message may arrive twice). Once Ready the food exists, so this is
    /// rejected and the decision goes to people.
    /// </summary>
    public void Cancel(DateTimeOffset now)
    {
        if (Status == TicketStatus.Cancelled)
        {
            return;
        }

        if (Status == TicketStatus.Ready)
        {
            throw new DomainException("Cannot cancel a ticket that is Ready: the food is already at the pass.");
        }

        Status = TicketStatus.Cancelled;
        CancelledAt = now;
    }

    private void EnsureStatus(TicketStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new DomainException($"Cannot {action} a ticket that is {Status} (it must be {expected}).");
        }
    }
}
