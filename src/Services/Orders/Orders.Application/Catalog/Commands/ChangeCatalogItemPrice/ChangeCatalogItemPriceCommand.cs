using MediatR;

namespace Comandas.Orders.Application.Catalog.Commands.ChangeCatalogItemPrice;

/// <summary>Apply a price change published by Menu (MenuItemPriceChanged) to the local copy.</summary>
public sealed record ChangeCatalogItemPriceCommand(Guid MenuItemId, decimal Price, string Currency, DateTimeOffset OccurredAt)
    : IRequest;
