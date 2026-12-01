using Comandas.SharedKernel.Domain;

namespace Comandas.Kitchen.Domain.Tickets;

/// <summary>What to cook and how many (Value Object). No prices: the kitchen does not care.</summary>
public sealed class TicketItem : ValueObject
{
    private TicketItem(Guid menuItemId, string name, int quantity)
    {
        MenuItemId = menuItemId;
        Name = name;
        Quantity = quantity;
    }

    // Parameterless constructor for EF Core materialization only.
    private TicketItem()
    {
        Name = string.Empty; // Set by EF Core when loading from the database.
    }

    public Guid MenuItemId { get; private set; }

    public string Name { get; private set; }

    public int Quantity { get; private set; }

    public static TicketItem Of(Guid menuItemId, string name, int quantity)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("A ticket item needs a name.");
        }

        return quantity > 0 ? new TicketItem(menuItemId, name.Trim(), quantity)
            : throw new DomainException($"A ticket item needs a positive quantity (was {quantity}).");
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return MenuItemId;
        yield return Name;
        yield return Quantity;
    }
}
