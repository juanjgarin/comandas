namespace Comandas.Kitchen.Domain.Tickets;

/// <summary>Where a ticket is in the kitchen. Stored as text.</summary>
public enum TicketStatus
{
    Pending,
    InPreparation,
    Ready,

    /// <summary>The order was cancelled in Orders before the food was ready (step 4.9): nothing more to cook.</summary>
    Cancelled,
}
