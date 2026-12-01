namespace Comandas.Kitchen.Domain.Tickets;

/// <summary>Where a ticket is in the kitchen. Stored as text.</summary>
public enum TicketStatus
{
    Pending,
    InPreparation,
    Ready,
}
