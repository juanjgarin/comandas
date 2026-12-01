using Comandas.Kitchen.Application.Tickets;
using Comandas.Kitchen.Application.Tickets.Commands;
using Comandas.Kitchen.Application.Tickets.Queries;
using Comandas.Kitchen.Domain.Tickets;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Comandas.Kitchen.API.Controllers;

/// <summary>The kitchen screen: see the tickets, start one, mark it ready. Thin HTTP adapter.</summary>
[ApiController]
[Route("api/kitchen/tickets")]
[Produces("application/json")]
public sealed class TicketsController(ISender sender) : ControllerBase
{
    /// <summary>Tickets, oldest first; e.g. <c>?status=Pending</c> for what is waiting to be cooked.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TicketDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> GetTickets([FromQuery] TicketStatus? status, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTicketsQuery(status), cancellationToken));

    [HttpPost("{id:guid}/start")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Start(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new StartTicketPreparationCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/ready")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Ready(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new MarkTicketReadyCommand(id), cancellationToken);
        return NoContent();
    }
}
