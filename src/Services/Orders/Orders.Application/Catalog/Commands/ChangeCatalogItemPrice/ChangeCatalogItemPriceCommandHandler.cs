using Comandas.Orders.Application.Abstractions;
using Comandas.SharedKernel.ValueObjects;
using MediatR;

namespace Comandas.Orders.Application.Catalog.Commands.ChangeCatalogItemPrice;

public sealed class ChangeCatalogItemPriceCommandHandler(ICatalogRepository catalog, IUnitOfWork unitOfWork)
    : IRequestHandler<ChangeCatalogItemPriceCommand>
{
    public async Task Handle(ChangeCatalogItemPriceCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Unknown item: it was removed meanwhile, or its MenuItemCreated has not arrived yet. Nothing to change;
        // the snapshot in MenuItemCreated carries the current price when it arrives.
        var item = await catalog.GetByIdAsync(request.MenuItemId, cancellationToken);
        if (item is null)
        {
            return;
        }

        item.ApplyPriceChange(Money.Of(request.Price, request.Currency), request.OccurredAt);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
