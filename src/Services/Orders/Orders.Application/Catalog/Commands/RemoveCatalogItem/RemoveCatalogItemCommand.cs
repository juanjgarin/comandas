using MediatR;

namespace Comandas.Orders.Application.Catalog.Commands.RemoveCatalogItem;

/// <summary>
/// The item left Menu (MenuItemRemoved): it can no longer be ordered. Existing order lines are unaffected, because
/// each line keeps its own snapshot (name, price).
/// </summary>
public sealed record RemoveCatalogItemCommand(Guid MenuItemId) : IRequest;
