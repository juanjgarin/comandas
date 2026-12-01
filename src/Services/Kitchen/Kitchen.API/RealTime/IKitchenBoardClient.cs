using Comandas.Kitchen.Application.Tickets;

namespace Comandas.Kitchen.API.RealTime;

/// <summary>
/// What the server can call on a connected kitchen screen (strongly typed hub): the message name is this method's
/// name, checked by the compiler instead of a string repeated on both sides.
/// </summary>
public interface IKitchenBoardClient
{
    /// <summary>A ticket was created or changed: the screen inserts or replaces it by <see cref="TicketDto.Id"/>.</summary>
    Task TicketChanged(TicketDto ticket);
}
