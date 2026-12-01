using Comandas.SharedKernel.Domain;
using Comandas.SharedKernel.ValueObjects;

namespace Comandas.Orders.Domain.Catalog;

/// <summary>
/// Orders' local, read-only copy of a menu item: only what is needed to SELL it (step 4.5). The Menu service owns
/// the item; this copy changes only when Menu's integration events arrive (data ownership, eventual consistency).
/// </summary>
/// <remarks>
/// Messages can arrive late or out of order, so every change carries the time it happened at Menu, and a change
/// older than the last one applied is ignored (<see cref="LastChangedAt"/>).
/// </remarks>
public sealed class CatalogItem : Entity<Guid>
{
    public const int NameMaxLength = 100;
    public const int KindMaxLength = 20;

    private CatalogItem(Guid id)
        : base(id)
    {
        Name = string.Empty;
        Kind = string.Empty;
        Price = null!; // Set right away by Apply, the only way to give it a value.
    }

    // Parameterless constructor for EF Core materialization only.
    private CatalogItem()
    {
        Name = string.Empty; // Set by EF Core when loading from the database.
        Kind = string.Empty;
        Price = null!; // Set by EF Core: the owned Money is required.
    }

    public string Name { get; private set; }

    /// <summary>"Dish" or "Combo", as published by Menu (informative: Orders sells both the same way).</summary>
    public string Kind { get; private set; }

    public Money Price { get; private set; }

    public bool CanBeOrdered { get; private set; }

    public bool IsTwoForOneEligible { get; private set; }

    /// <summary>When (at Menu) the last change applied here happened.</summary>
    public DateTimeOffset LastChangedAt { get; private set; }

    public static CatalogItem Create(
        Guid id, string name, string kind, Money price, bool canBeOrdered, bool isTwoForOneEligible, DateTimeOffset occurredAt)
    {
        var item = new CatalogItem(id);
        item.Apply(name, kind, price, canBeOrdered, isTwoForOneEligible, occurredAt);
        return item;
    }

    /// <summary>Replaces the whole copy with a newer snapshot. Returns false (and changes nothing) for an older one.</summary>
    public bool ApplySnapshot(
        string name, string kind, Money price, bool canBeOrdered, bool isTwoForOneEligible, DateTimeOffset occurredAt)
    {
        if (occurredAt < LastChangedAt)
        {
            return false;
        }

        Apply(name, kind, price, canBeOrdered, isTwoForOneEligible, occurredAt);
        return true;
    }

    /// <summary>Applies a newer price. Returns false (and changes nothing) for a change older than the last one.</summary>
    public bool ApplyPriceChange(Money price, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(price);

        if (occurredAt < LastChangedAt)
        {
            return false;
        }

        Price = ValidatePrice(price);
        LastChangedAt = occurredAt;
        return true;
    }

    private void Apply(string name, string kind, Money price, bool canBeOrdered, bool isTwoForOneEligible, DateTimeOffset occurredAt)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > NameMaxLength)
        {
            throw new DomainException($"A catalog item needs a name of at most {NameMaxLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(kind) || kind.Length > KindMaxLength)
        {
            throw new DomainException($"A catalog item needs a kind of at most {KindMaxLength} characters.");
        }

        Name = name.Trim();
        Kind = kind;
        Price = ValidatePrice(price);
        CanBeOrdered = canBeOrdered;
        IsTwoForOneEligible = isTwoForOneEligible;
        LastChangedAt = occurredAt;
    }

    private static Money ValidatePrice(Money price)
    {
        ArgumentNullException.ThrowIfNull(price);
        return price.Amount > 0 ? price : throw new DomainException("A catalog item must have a price greater than zero.");
    }
}
