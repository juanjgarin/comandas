using MediatR;

namespace Comandas.Orders.Application.Catalog.Commands.SyncCatalogItem;

/// <summary>
/// Make the local copy of a menu item match Menu's snapshot (from MenuItemCreated). Upsert: creating an item that
/// already exists updates it, so a redelivered message is harmless.
/// </summary>
public sealed record SyncCatalogItemCommand(
    Guid MenuItemId,
    string Name,
    string Kind,
    decimal Price,
    string Currency,
    bool CanBeOrdered,
    bool IsTwoForOneEligible,
    DateTimeOffset OccurredAt) : IRequest;
