using Comandas.SharedKernel.Domain;

namespace Comandas.Orders.Domain.Orders.Events;

/// <summary>
/// The order was sent to the kitchen. Carries what was confirmed, because it is turned into the OrderConfirmed
/// integration event BEFORE the save (step 4.3, Outbox), when the order is not in the database yet.
/// </summary>
public sealed record OrderConfirmedDomainEvent(Guid OrderId, int TableNumber, IReadOnlyList<ConfirmedItem> Items)
    : IDomainEvent;
