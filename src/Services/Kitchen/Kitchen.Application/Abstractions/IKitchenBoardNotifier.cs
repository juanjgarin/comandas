namespace Comandas.Kitchen.Application.Abstractions;

/// <summary>
/// Port for real-time push (step 5.1): tells the screens watching the kitchen board that a ticket changed.
/// Declared here, implemented by the API with SignalR (Dependency Inversion): the use cases do not know how the
/// screens are reached.
/// </summary>
/// <remarks>
/// Called AFTER the change is saved, and never throws: the change already happened, so a failed push must not undo
/// it or fail the request; a screen that missed it catches up on its next load.
/// </remarks>
public interface IKitchenBoardNotifier
{
    Task TicketChangedAsync(Guid ticketId, CancellationToken cancellationToken);
}
