using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Domain.Catalog;
using Comandas.SharedKernel.ValueObjects;
using MediatR;

namespace Comandas.Orders.Application.Catalog.Commands.SyncCatalogItem;

public sealed class SyncCatalogItemCommandHandler(ICatalogRepository catalog, IUnitOfWork unitOfWork)
    : IRequestHandler<SyncCatalogItemCommand>
{
    public async Task Handle(SyncCatalogItemCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var price = Money.Of(request.Price, request.Currency);

        var existing = await catalog.GetByIdAsync(request.MenuItemId, cancellationToken);
        if (existing is null)
        {
            catalog.Add(CatalogItem.Create(
                request.MenuItemId, request.Name, request.Kind, price, request.CanBeOrdered, request.IsTwoForOneEligible, request.OccurredAt));
        }
        else
        {
            // Older than what we have: ignored by the domain (messages can arrive out of order).
            existing.ApplySnapshot(request.Name, request.Kind, price, request.CanBeOrdered, request.IsTwoForOneEligible, request.OccurredAt);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
