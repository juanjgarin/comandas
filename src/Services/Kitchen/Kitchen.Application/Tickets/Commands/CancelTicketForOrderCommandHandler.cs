using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Domain.Tickets;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Comandas.Kitchen.Application.Tickets.Commands;

/// <summary>
/// Compensating action (step 4.9): there is no distributed transaction to roll the confirmation back, so the kitchen
/// undoes ITS part when it learns about the cancellation. Every outcome is final, so the message is never retried:
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>No ticket: the order never reached the kitchen (e.g. cancelled before confirming). Nothing to undo.</item>
/// <item>Already cancelled: a repeated message. Nothing to do (idempotent).</item>
/// <item>Ready: the food exists; a person decides what to do with it. Logged as a warning, not an error.</item>
/// <item>Otherwise the ticket is cancelled.</item>
/// </list>
/// </remarks>
public sealed partial class CancelTicketForOrderCommandHandler(
    IKitchenTicketRepository tickets,
    IUnitOfWork unitOfWork,
    IKitchenBoardNotifier board,
    ILogger<CancelTicketForOrderCommandHandler> logger) : IRequestHandler<CancelTicketForOrderCommand>
{
    public async Task Handle(CancelTicketForOrderCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var ticket = await tickets.GetByOrderIdAsync(request.OrderId, cancellationToken);
        if (ticket is null)
        {
            return;
        }

        if (ticket.Status == TicketStatus.Ready)
        {
            LogCancelledAfterReady(logger, request.OrderId, ticket.TableNumber);
            return;
        }

        ticket.Cancel(request.CancelledAt);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await board.TicketChangedAsync(ticket.Id, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Order {OrderId} (table {TableNumber}) was cancelled but its food is already ready")]
    private static partial void LogCancelledAfterReady(ILogger logger, Guid orderId, int tableNumber);
}
