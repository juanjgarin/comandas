using Comandas.Menu.API.Contracts;
using Comandas.Menu.Application.MenuItems;
using Comandas.Menu.Application.MenuItems.Commands.ChangeDishPrice;
using Comandas.Menu.Application.MenuItems.Commands.CreateCombo;
using Comandas.Menu.Application.MenuItems.Commands.CreateDish;
using Comandas.Menu.Application.MenuItems.Commands.RemoveMenuItem;
using Comandas.Menu.Application.MenuItems.Queries.GetMenu;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Comandas.Menu.API.Controllers;

/// <summary>The menu: read it, add dishes and combos, change a dish's price, remove items. Thin HTTP adapter.</summary>
[ApiController]
[Route("api/menu")]
[Produces("application/json")]
public sealed class MenuController(ISender sender) : ControllerBase
{
    /// <summary>Every menu item (dishes and combos) with its current price and availability.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<MenuItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MenuItemDto>>> GetMenu(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMenuQuery(), cancellationToken));

    [HttpPost("dishes")]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreatedResponse>> CreateDish(CreateDishRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = await sender.Send(new CreateDishCommand(request.Name, request.Price, request.IsTwoForOneEligible), cancellationToken);
        return CreatedAtAction(nameof(GetMenu), null, new CreatedResponse(id));
    }

    [HttpPost("combos")]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreatedResponse>> CreateCombo(CreateComboRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = await sender.Send(
            new CreateComboCommand(
                request.Name,
                request.DiscountPercentage,
                [.. (request.Components ?? []).Select(component => new ComboComponentInput(component.MenuItemId, component.Quantity))]),
            cancellationToken);
        return CreatedAtAction(nameof(GetMenu), null, new CreatedResponse(id));
    }

    /// <summary>Changes a dish's price; combos that contain it follow automatically (their price is calculated).</summary>
    [HttpPut("{id:guid}/price")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePrice(Guid id, ChangePriceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await sender.Send(new ChangeDishPriceCommand(id, request.Price), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new RemoveMenuItemCommand(id), cancellationToken);
        return NoContent();
    }
}
