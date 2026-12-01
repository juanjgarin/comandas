using Comandas.Kitchen.Application.Abstractions;
using Microsoft.AspNetCore.SignalR;

namespace Comandas.Kitchen.API.RealTime;

/// <summary>
/// Adapter for <see cref="IKitchenBoardNotifier"/>: reads the ticket as the board shows it and pushes it to every
/// connected screen. Sends the whole ticket (not just "something changed"), so a screen needs no extra request.
/// </summary>
internal sealed partial class SignalRKitchenBoardNotifier(
    IHubContext<KitchenHub, IKitchenBoardClient> hub,
    IKitchenTicketReadService tickets,
    ILogger<SignalRKitchenBoardNotifier> logger) : IKitchenBoardNotifier
{
    public async Task TicketChangedAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        try
        {
            var ticket = await tickets.GetTicketAsync(ticketId, cancellationToken);
            if (ticket is not null)
            {
                await hub.Clients.All.TicketChanged(ticket);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The change is already saved: a failed push is logged, never turned into a failed request or message.
            LogPushFailed(logger, exception, ticketId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not push ticket {TicketId} to the kitchen screens")]
    private static partial void LogPushFailed(ILogger logger, Exception exception, Guid ticketId);
}
