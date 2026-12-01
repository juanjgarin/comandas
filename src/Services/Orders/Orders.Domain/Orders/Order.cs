using Comandas.Orders.Domain.Discounts;
using Comandas.Orders.Domain.Catalog;
using Comandas.Orders.Domain.Orders.Events;
using Comandas.Orders.Domain.Orders.States;
using Comandas.SharedKernel.Domain;
using Comandas.SharedKernel.ValueObjects;

namespace Comandas.Orders.Domain.Orders;

/// <summary>
/// A table's order (aggregate root). The only entry point to change the order and its lines,
/// so every rule about lines, quantities and totals is enforced here, in one place.
/// </summary>
public sealed class Order : AggregateRoot<Guid>
{
    public const int MinTableNumber = 1;
    public const int MaxTableNumber = 999;

    private readonly List<OrderLine> _lines = [];

    private Order(Guid id, int tableNumber, string currency)
        : base(id)
    {
        TableNumber = tableNumber;
        Currency = currency;
        Status = OrderStatus.Created;
    }

    // Parameterless constructor for EF Core materialization only.
    private Order()
    {
        Currency = string.Empty; // Set by EF Core when loading from the database.
    }

    public int TableNumber { get; private set; }

    /// <summary>Every line of the order must be priced in this currency.</summary>
    public string Currency { get; private set; }

    /// <summary>Where the order is in its lifecycle. Persisted as-is; the behavior comes from <see cref="State"/>.</summary>
    public OrderStatus Status { get; private set; }

    public IReadOnlyCollection<OrderLine> Lines => _lines.AsReadOnly();

    /// <summary>Sum of all line totals, before any discount.</summary>
    public Money Subtotal => _lines.Aggregate(Money.Zero(Currency), (total, line) => total + line.LineTotal);

    /// <summary>The discount currently applied, or <c>null</c> when the order has none.</summary>
    public AppliedDiscount? Discount { get; private set; }

    /// <summary>What the customer pays: subtotal minus the applied discount.</summary>
    public Money Total => Discount is null ? Subtotal : Subtotal - Discount.Amount;

    // State pattern: the object that knows what is allowed in the current status.
    private OrderState State => OrderState.From(Status);

    public static Order Create(int tableNumber, string currency)
    {
        if (tableNumber is < MinTableNumber or > MaxTableNumber)
        {
            throw new DomainException($"Table number must be between {MinTableNumber} and {MaxTableNumber} (was {tableNumber}).");
        }

        // Money already knows how to validate and normalize an ISO currency code: reuse it instead of duplicating the rule.
        var normalizedCurrency = Money.Zero(currency).Currency;

        var order = new Order(Guid.CreateVersion7(), tableNumber, normalizedCurrency);
        order.Raise(new OrderCreatedDomainEvent(order.Id, order.TableNumber));
        return order;
    }

    /// <summary>
    /// Adds an item to the order. If the same item with the same price is already there, its quantity grows
    /// instead of creating a second line.
    /// </summary>
    public OrderLine AddItem(CatalogItem item, Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(quantity);
        EnsureLinesCanBeEdited();

        if (!item.CanBeOrdered)
        {
            throw new DomainException($"'{item.Name}' cannot be ordered right now.");
        }

        var price = item.Price;
        if (price.Currency != Currency)
        {
            throw new DomainException($"'{item.Name}' is priced in {price.Currency} but the order uses {Currency}.");
        }

        // Merge only when the whole snapshot matches (price and 2-for-1 flag): if the menu changed in between,
        // the new units are sold under the new conditions, on their own line.
        var existing = _lines.Find(line =>
            line.MenuItemId == item.Id
            && line.UnitPrice == price
            && line.IsTwoForOneEligible == item.IsTwoForOneEligible);
        if (existing is not null)
        {
            existing.Increase(quantity);
            ClearDiscount();
            return existing;
        }

        var newLine = new OrderLine(item, quantity);
        _lines.Add(newLine);
        ClearDiscount();
        return newLine;
    }

    public void ChangeLineQuantity(Guid lineId, Quantity newQuantity)
    {
        ArgumentNullException.ThrowIfNull(newQuantity);
        EnsureLinesCanBeEdited();

        GetLine(lineId).ChangeQuantity(newQuantity);
        ClearDiscount();
    }

    public void RemoveLine(Guid lineId)
    {
        EnsureLinesCanBeEdited();

        _lines.Remove(GetLine(lineId));
        ClearDiscount();
    }

    /// <summary>
    /// Runs the given discount strategy against this order and stores the result as a snapshot.
    /// Which strategy to use is decided outside (by <see cref="IDiscountFactory"/>); the order only guarantees
    /// that whatever it stores keeps the total consistent. A strategy that saves nothing
    /// (e.g. <see cref="NoDiscount"/>) leaves the order without a discount.
    /// </summary>
    public void ApplyDiscount(IDiscountStrategy strategy)
    {
        ArgumentNullException.ThrowIfNull(strategy);

        // The discount follows the same rule as the lines it is calculated from: editable only before confirmation.
        if (!State.CanEditLines)
        {
            throw new DomainException($"Cannot apply a discount to an order that is {Status}.");
        }

        var amount = strategy.CalculateDiscount(DiscountContext.For(this));

        // Aggregate consistency: the order does not blindly trust the strategy, because a wrong amount here
        // would mean a wrong bill.
        if (amount.Currency != Currency)
        {
            throw new DomainException($"The discount is in {amount.Currency} but the order uses {Currency}.");
        }

        if (amount.Amount > Subtotal.Amount)
        {
            throw new DomainException($"The discount ({amount}) cannot be larger than the subtotal ({Subtotal}).");
        }

        Discount = amount.Amount == 0 ? null : AppliedDiscount.Of(strategy.Description, amount);
    }

    // --- Lifecycle (State pattern): Order delegates; the current state decides or throws. ---
    // Each successful transition announces itself with a domain event (Observer). The event is raised
    // AFTER the transition, so a rejected transition announces nothing.

    public void Confirm()
    {
        if (_lines.Count == 0)
        {
            throw new DomainException("Cannot confirm an order without lines.");
        }

        TransitionTo(State.Confirm());
        Raise(new OrderConfirmedDomainEvent(
            Id,
            TableNumber,
            [.. _lines.Select(line => new ConfirmedItem(line.MenuItemId, line.ItemName, line.Quantity.Value))]));
    }

    public void StartPreparation()
    {
        TransitionTo(State.StartPreparation());
        Raise(new OrderPreparationStartedDomainEvent(Id));
    }

    public void MarkReady()
    {
        TransitionTo(State.MarkReady());
        Raise(new OrderReadyDomainEvent(Id, TableNumber));
    }

    public void Deliver()
    {
        TransitionTo(State.Deliver());
        Raise(new OrderDeliveredDomainEvent(Id));
    }

    public void Cancel()
    {
        TransitionTo(State.Cancel());
        Raise(new OrderCancelledDomainEvent(Id));
    }

    // --- Kitchen progress (step 4.8, choreography): the kitchen REPORTS facts through messages, it does not ask. ---
    // Messages can arrive twice (a re-publish has a new id, so the Inbox does not catch it) or out of order (each
    // event has its own queue), so these methods are idempotent: a fact the order already reflects is ignored, and a
    // "ready" that overtakes its "started" catches up through both transitions, so no event is lost.

    /// <summary>The kitchen started cooking. Ignored if the order is already past that point or was cancelled.</summary>
    public void RecordKitchenStarted()
    {
        EnsureKnownToTheKitchen();
        if (Status == OrderStatus.Confirmed)
        {
            StartPreparation();
        }
    }

    /// <summary>The kitchen finished. Ignored if the order is already ready (or delivered) or was cancelled.</summary>
    public void RecordKitchenReady()
    {
        EnsureKnownToTheKitchen();
        if (Status == OrderStatus.Confirmed)
        {
            StartPreparation(); // the "started" message is late or lost: the order went through that state anyway
        }

        if (Status == OrderStatus.InPreparation)
        {
            MarkReady();
        }
    }

    private void TransitionTo(OrderState next) => Status = next.Status;

    // The kitchen only learns about confirmed orders, so news about an order still being written means a bug.
    private void EnsureKnownToTheKitchen()
    {
        if (Status == OrderStatus.Created)
        {
            throw new DomainException($"The kitchen cannot report progress on order {Id}: it was never confirmed.");
        }
    }

    // Decision for step 2.5: the discount is a snapshot calculated over the lines it saw. When the lines change,
    // that amount may no longer be right (e.g. a 2-for-1 pair is removed), so it is dropped and must be applied
    // again. This keeps the stored amount and the total always consistent with the current lines.
    private void ClearDiscount() => Discount = null;

    private void EnsureLinesCanBeEdited()
    {
        if (!State.CanEditLines)
        {
            throw new DomainException($"Cannot change the lines of an order that is {Status}.");
        }
    }

    private OrderLine GetLine(Guid lineId) =>
        _lines.Find(line => line.Id == lineId)
        ?? throw new DomainException($"Order {Id} has no line {lineId}.");
}
